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

public sealed record ResendVerificationEmailCommand : ICommand
{
    /// <summary>
    /// The email address of the user requesting a new verification email.
    /// </summary>
    public required string Email { get; init; }

    /// <summary>
    /// Client IP address for rate limiting (set by endpoint).
    /// </summary>
    public string? ClientIp { get; init; }
}

internal sealed partial class ResendVerificationEmailCommandHandler(
    IApplicationDbContext context,
    IEmailService emailService,
    IRateLimitService rateLimitService,
    ILogger<ResendVerificationEmailCommandHandler> logger
) : ICommandHandler<ResendVerificationEmailCommand>
{
    private const int MaxAttemptsPerHour = 3;
    private const int RateLimitWindowMinutes = 60;
    private const string RateLimitKey = "resend-verification";
    private const int TokenExpirationHours = 24;

    public async Task<Result> Handle(ResendVerificationEmailCommand command, CancellationToken cancellationToken = default)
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

        if (user.IsEmailVerified)
        {
            LogAlreadyVerified(command.Email);
            // Always return success to not reveal verification status
            return Result.Success();
        }

        // Invalidate any existing unused tokens for this user
        var existingTokens = await context.EmailVerificationTokens
            .Where(x => x.UserId == user.Id && x.UsedOnUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        context.EmailVerificationTokens.RemoveRange(existingTokens);

        // Generate a secure random token
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var tokenHash = ForgotPasswordCommandHandler.HashToken(rawToken);

        var verificationToken = new EmailVerificationToken
        {
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresOnUtc = DateTimeOffset.UtcNow.AddHours(TokenExpirationHours)
        };

        context.EmailVerificationTokens.Add(verificationToken);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Record the rate limit attempt
        if (!string.IsNullOrEmpty(command.ClientIp))
        {
            rateLimitService.RecordRequest(RateLimitKey, command.ClientIp);
        }

        // Send the verification email
        var emailResult = await emailService.SendEmailVerificationAsync(
            user.Email,
            user.FirstName,
            rawToken,
            user.LanguagePreference,
            cancellationToken).ConfigureAwait(false);

        if (emailResult.IsFailure)
        {
            LogEmailFailed(user.Id, user.Email, emailResult.ApplicationError.Message);
        }

        LogVerificationEmailResent(command.Email, user.Id);

        return Result.Success();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Verification email resent for {Email} (UserId: {UserId})")]
    private partial void LogVerificationEmailResent(string email, Guid userId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Resend verification requested for non-existent email {Email}")]
    private partial void LogUserNotFound(string email);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Resend verification requested for already verified email {Email}")]
    private partial void LogAlreadyVerified(string email);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Resend verification rate limited for IP {ClientIp}")]
    private partial void LogRateLimited(string clientIp);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to send verification email to {Email} for user {UserId}: {Error}")]
    private partial void LogEmailFailed(Guid userId, string email, string error);
}

internal sealed class ResendVerificationEmailCommandValidator : AbstractValidator<ResendVerificationEmailCommand>
{
    public ResendVerificationEmailCommandValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Email must be a valid email address.");
    }
}