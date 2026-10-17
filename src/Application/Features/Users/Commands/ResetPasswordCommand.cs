using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using FluentValidation;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record ResetPasswordCommand : ICommand
{
    /// <summary>
    /// The raw password reset token from the email link.
    /// </summary>
    public required string Token { get; init; }

    /// <summary>
    /// The new password to set.
    /// </summary>
    public required string NewPassword { get; init; }
}

internal sealed partial class ResetPasswordCommandHandler(
    IApplicationDbContext context,
    IPasswordHasher passwordHasher,
    IEmailService emailService,
    ILogger<ResetPasswordCommandHandler> logger
) : ICommandHandler<ResetPasswordCommand>
{
    public async Task<Result> Handle(ResetPasswordCommand command, CancellationToken cancellationToken = default)
    {
        var tokenHash = ForgotPasswordCommandHandler.HashToken(command.Token);

        var resetToken = await context.PasswordResetTokens
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken)
            .ConfigureAwait(false);

        if (resetToken is null)
        {
            LogInvalidToken();
            return Result.Failure(UserErrors.InvalidResetToken);
        }

        if (resetToken.IsUsed)
        {
            LogTokenAlreadyUsed(resetToken.Id);
            return Result.Failure(UserErrors.InvalidResetToken);
        }

        if (resetToken.IsExpired)
        {
            LogTokenExpired(resetToken.Id);
            return Result.Failure(UserErrors.ResetTokenExpired);
        }

        if (resetToken.User is null)
        {
            LogUserNotFound(resetToken.UserId);
            return Result.Failure(UserErrors.NotFound);
        }

        // Atomically claim the token so it can only be used once, even under concurrent requests
        var now = DateTimeOffset.UtcNow;
        var claimed = await context.PasswordResetTokens
            .Where(x => x.Id == resetToken.Id && x.UsedOnUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UsedOnUtc, now), cancellationToken)
            .ConfigureAwait(false);

        if (claimed != 1)
        {
            LogTokenAlreadyUsed(resetToken.Id);
            return Result.Failure(UserErrors.InvalidResetToken);
        }

        // Update the password
        resetToken.User.PasswordHash = passwordHasher.Hash(command.NewPassword);

        // Invalidate all refresh tokens for this user (force re-login)
        var refreshTokens = await context.RefreshTokens
            .Where(x => x.UserId == resetToken.UserId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        context.RefreshTokens.RemoveRange(refreshTokens);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        LogPasswordReset(resetToken.UserId);

        // Send confirmation email
        var emailResult = await emailService.SendPasswordResetConfirmationEmailAsync(
            resetToken.User.Email,
            resetToken.User.LanguagePreference,
            cancellationToken).ConfigureAwait(false);

        if (emailResult.IsFailure)
        {
            LogEmailFailed(resetToken.UserId, resetToken.User.Email, emailResult.ApplicationError.Message);
        }

        return Result.Success();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Password reset attempted with invalid token")]
    private partial void LogInvalidToken();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Password reset attempted with already used token {TokenId}")]
    private partial void LogTokenAlreadyUsed(Guid tokenId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Password reset attempted with expired token {TokenId}")]
    private partial void LogTokenExpired(Guid tokenId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Password reset token references non-existent user {UserId}")]
    private partial void LogUserNotFound(Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Password successfully reset for user {UserId}")]
    private partial void LogPasswordReset(Guid userId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to send password reset confirmation email to {Email} for user {UserId}: {Error}")]
    private partial void LogEmailFailed(Guid userId, string email, string error);
}

internal sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.Token)
            .NotEmpty().WithMessage("Reset token is required.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("New password is required.")
            .MinimumLength(8).WithMessage("New password must be at least 8 characters long.")
            .MaximumLength(128).WithMessage("New password must not exceed 128 characters.");
    }
}