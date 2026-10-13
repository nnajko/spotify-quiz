using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using FluentValidation;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record VerifyEmailCommand : ICommand
{
    /// <summary>
    /// The raw verification token from the email link.
    /// </summary>
    public required string Token { get; init; }
}

internal sealed partial class VerifyEmailCommandHandler(
    IApplicationDbContext context,
    ICreditService creditService,
    IEmailService emailService,
    ILogger<VerifyEmailCommandHandler> logger
) : ICommandHandler<VerifyEmailCommand>
{
    private const string RegistrationBonusSource = "registration_bonus";

    public async Task<Result> Handle(VerifyEmailCommand command, CancellationToken cancellationToken = default)
    {
        var tokenHash = ForgotPasswordCommandHandler.HashToken(command.Token);

        var verificationToken = await context.EmailVerificationTokens
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken)
            .ConfigureAwait(false);

        if (verificationToken is null)
        {
            LogInvalidToken();
            return Result.Failure(UserErrors.InvalidVerificationToken);
        }

        if (verificationToken.IsUsed)
        {
            LogTokenAlreadyUsed(verificationToken.Id);
            return Result.Failure(UserErrors.AlreadyVerified);
        }

        if (verificationToken.IsExpired)
        {
            LogTokenExpired(verificationToken.Id);
            return Result.Failure(UserErrors.InvalidVerificationToken);
        }

        if (verificationToken.User is null)
        {
            LogUserNotFound(verificationToken.UserId);
            return Result.Failure(UserErrors.NotFound);
        }

        if (verificationToken.User.IsEmailVerified)
        {
            return Result.Failure(UserErrors.AlreadyVerified);
        }

        // Atomically claim the token so concurrent requests can't each grant a welcome credit
        var now = DateTimeOffset.UtcNow;
        var claimed = await context.EmailVerificationTokens
            .Where(x => x.Id == verificationToken.Id && x.UsedOnUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UsedOnUtc, now), cancellationToken)
            .ConfigureAwait(false);

        if (claimed != 1)
        {
            LogTokenAlreadyUsed(verificationToken.Id);
            return Result.Failure(UserErrors.AlreadyVerified);
        }

        // Verify the email - also conditional on the user, so a concurrent Google sign-in (which
        // verifies the same account) and this link can't both grant the welcome credit
        var verified = await context.Users
            .Where(x => x.Id == verificationToken.UserId && x.EmailVerifiedOnUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailVerifiedOnUtc, now), cancellationToken)
            .ConfigureAwait(false);

        if (verified != 1)
        {
            return Result.Failure(UserErrors.AlreadyVerified);
        }

        LogEmailVerified(verificationToken.UserId);

        // Grant welcome credit
        var creditResult = await creditService
            .GrantCreditAsync(verificationToken.UserId, RegistrationBonusSource, ct: cancellationToken)
            .ConfigureAwait(false);

        if (creditResult.IsSuccess)
        {
            LogWelcomeBonusGranted(creditResult.Value.Id, verificationToken.UserId);
        }
        else
        {
            LogWelcomeBonusFailed(verificationToken.UserId, creditResult.ApplicationError.Message);
        }

        // Send welcome email
        var emailResult = await emailService.SendWelcomeEmailAsync(
            verificationToken.User.Email,
            verificationToken.User.FirstName,
            verificationToken.User.LanguagePreference,
            cancellationToken).ConfigureAwait(false);

        if (emailResult.IsFailure)
        {
            LogEmailFailed(verificationToken.UserId, verificationToken.User.Email, emailResult.ApplicationError.Message);
        }

        // Notify admin of the new active user. Fire-and-forget on failure — admin notice
        // is informational and shouldn't fail user signup if SES is misbehaving.
        var adminEmailResult = await emailService.SendAdminNewUserNotificationAsync(
            verificationToken.User.Email,
            verificationToken.User.FirstName,
            verificationToken.User.LastName,
            cancellationToken).ConfigureAwait(false);

        if (adminEmailResult.IsFailure)
        {
            LogAdminNotificationFailed(verificationToken.UserId, adminEmailResult.ApplicationError.Message);
        }

        return Result.Success();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Email verification attempted with invalid token")]
    private partial void LogInvalidToken();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Email verification attempted with already used token {TokenId}")]
    private partial void LogTokenAlreadyUsed(Guid tokenId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Email verification attempted with expired token {TokenId}")]
    private partial void LogTokenExpired(Guid tokenId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Email verification token references non-existent user {UserId}")]
    private partial void LogUserNotFound(Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Email verified for user {UserId}")]
    private partial void LogEmailVerified(Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Granted welcome bonus credit {CreditId} to verified user {UserId}")]
    private partial void LogWelcomeBonusGranted(Guid creditId, Guid userId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to grant welcome bonus credit to verified user {UserId}: {Error}")]
    private partial void LogWelcomeBonusFailed(Guid userId, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to send welcome email to {Email} for user {UserId}: {EmailError}")]
    private partial void LogEmailFailed(Guid userId, string email, string emailError);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to send admin new-user notification for {UserId}: {Error}")]
    private partial void LogAdminNotificationFailed(Guid userId, string error);
}

internal sealed class VerifyEmailCommandValidator : AbstractValidator<VerifyEmailCommand>
{
    public VerifyEmailCommandValidator()
    {
        RuleFor(x => x.Token)
            .NotEmpty().WithMessage("Verification token is required.");
    }
}