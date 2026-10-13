using System.Security.Cryptography;

using Application.Abstractions.Messaging;
using Application.Common;
using Application.Common.Interfaces;

using Domain.Entities;

using FluentValidation;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;

namespace Application.Features.Users.Commands;

public sealed record ForgotPasswordCommand : ICommand
{
    /// <summary>
    /// The email address of the user requesting a password reset.
    /// </summary>
    public required string Email { get; init; }

    /// <summary>
    /// Client IP address for rate limiting (set by endpoint).
    /// </summary>
    public string? ClientIp { get; init; }
}

internal sealed partial class ForgotPasswordCommandHandler(
    IApplicationDbContext context,
    IEmailService emailService,
    IRateLimitService rateLimitService,
    ILogger<ForgotPasswordCommandHandler> logger
) : ICommandHandler<ForgotPasswordCommand>
{
    private const int MaxAttemptsPerHour = 3;
    private const int RateLimitWindowMinutes = 60;
    private const string RateLimitKey = "forgot-password";
    private const int TokenExpirationHours = 1;

    public async Task<Result> Handle(ForgotPasswordCommand command, CancellationToken cancellationToken = default)
    {
        // Rate limit check - prevent abuse
        if (!string.IsNullOrEmpty(command.ClientIp) &&
            rateLimitService.IsRateLimited(RateLimitKey, command.ClientIp, MaxAttemptsPerHour, RateLimitWindowMinutes))
        {
            LogRateLimited(command.ClientIp);
            // Always return success to not reveal information
            return Result.Success();
        }

        var email = EmailNormalizer.Normalize(command.Email);
        var user = await context.Users
            .AsNoTracking()
#pragma warning disable CA1304, CA1311, CA1862 // EF translates ToLower() to SQL lower()
            .Where(x => x.Email.ToLower() == email)
#pragma warning restore CA1304, CA1311, CA1862
            .OrderBy(x => x.EmailVerifiedOnUtc == null)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            LogUserNotFound(command.Email);
            // Always return success to not reveal if the email exists
            return Result.Success();
        }

        // Invalidate any existing unused tokens for this user
        var existingTokens = await context.PasswordResetTokens
            .Where(x => x.UserId == user.Id && x.UsedOnUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        context.PasswordResetTokens.RemoveRange(existingTokens);

        // Generate a secure random token
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var tokenHash = HashToken(rawToken);

        var resetToken = new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresOnUtc = DateTimeOffset.UtcNow.AddHours(TokenExpirationHours)
        };

        context.PasswordResetTokens.Add(resetToken);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Record the rate limit attempt
        if (!string.IsNullOrEmpty(command.ClientIp))
        {
            rateLimitService.RecordRequest(RateLimitKey, command.ClientIp);
        }

        // Send the password reset email
        var emailResult = await emailService.SendPasswordResetEmailAsync(
            command.Email,
            rawToken,
            user.LanguagePreference,
            cancellationToken).ConfigureAwait(false);

        if (emailResult.IsFailure)
        {
            LogEmailFailed(user.Id, command.Email, emailResult.ApplicationError.Message);
        }

        LogPasswordResetRequested(command.Email, user.Id);

        return Result.Success();
    }

    internal static string HashToken(string token)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(token);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexStringLower(hash);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Password reset requested for {Email} (UserId: {UserId})")]
    private partial void LogPasswordResetRequested(string email, Guid userId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Password reset requested for non-existent email {Email}")]
    private partial void LogUserNotFound(string email);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Password reset rate limited for IP {ClientIp}")]
    private partial void LogRateLimited(string clientIp);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to send password reset email to {Email} for user {UserId}: {Error}")]
    private partial void LogEmailFailed(Guid userId, string email, string error);
}

internal sealed class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Email must be a valid email address.");
    }
}