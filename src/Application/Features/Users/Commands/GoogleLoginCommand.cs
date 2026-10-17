using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common;
using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Entities;

using FluentValidation;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

/// <summary>
/// Signs a user in with a Google Identity Services ID token. Links to an existing account by
/// Google subject or (verified) email, or creates a new, already-verified account.
/// </summary>
public sealed record GoogleLoginCommand : ICommand<Token>
{
    /// <summary>The ID token ("credential") returned by Google Identity Services.</summary>
    public required string IdToken { get; init; }

    /// <summary>Language for a newly created account ("sv" or "en").</summary>
    public string Language { get; init; } = "sv";
}

internal sealed partial class GoogleLoginCommandHandler(
    IApplicationDbContext context,
    IGoogleTokenValidator googleTokenValidator,
    ITokenProvider tokenProvider,
    ICreditService creditService,
    IEmailService emailService,
    ILogger<GoogleLoginCommandHandler> logger
) : ICommandHandler<GoogleLoginCommand, Token>
{
    private const string RegistrationBonusSource = "registration_bonus";
    private const int MaxNameLength = 50;
    private const int MaxEmailLength = 75;

    public async Task<Result<Token>> Handle(GoogleLoginCommand command, CancellationToken cancellationToken = default)
    {
        if (!googleTokenValidator.IsEnabled)
        {
            return Result.Failure<Token>(UserErrors.GoogleSignInDisabled);
        }

        var identityResult = await googleTokenValidator.ValidateAsync(command.IdToken, cancellationToken).ConfigureAwait(false);
        if (identityResult.IsFailure)
        {
            return Result.Failure<Token>(identityResult.ApplicationError);
        }

        var identity = identityResult.Value;

        // Google only proves ownership of the address when it says the email is verified
        if (!identity.EmailVerified)
        {
            return Result.Failure<Token>(UserErrors.GoogleEmailNotVerified);
        }

        var email = EmailNormalizer.Normalize(identity.Email);
        if (email.Length > MaxEmailLength)
        {
            return Result.Failure<Token>(UserErrors.InvalidGoogleToken);
        }

        var (user, error) = await FindAndLinkAsync(identity, email, cancellationToken).ConfigureAwait(false);
        if (error is not null)
        {
            return Result.Failure<Token>(error);
        }

        if (user is null)
        {
            user = await CreateUserAsync(identity, email, command.Language, cancellationToken).ConfigureAwait(false);

            // A concurrent sign-in created the account first (unique email/subject); link to that one
            if (user is null)
            {
                (user, error) = await FindAndLinkAsync(identity, email, cancellationToken).ConfigureAwait(false);
                if (error is not null)
                {
                    return Result.Failure<Token>(error);
                }

                if (user is null)
                {
                    return Result.Failure<Token>(UserErrors.InvalidGoogleToken);
                }
            }
        }

        return await IssueTokensAsync(user, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(User? User, ApplicationError? Error)> FindAndLinkAsync(
        GoogleIdentity identity,
        string email,
        CancellationToken cancellationToken)
    {
        var bySubject = await context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.GoogleSubject == identity.Subject, cancellationToken)
            .ConfigureAwait(false);

        if (bySubject is not null)
        {
            return (bySubject, null);
        }

        var byEmail = await context.Users
#pragma warning disable CA1304, CA1311, CA1862 // EF translates ToLower() to SQL lower()
            .Where(u => u.Email.ToLower() == email)
#pragma warning restore CA1304, CA1311, CA1862
            .OrderBy(u => u.EmailVerifiedOnUtc == null) // prefer the verified account if case-variants exist
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (byEmail is null)
        {
            return (null, null);
        }

        if (byEmail.GoogleSubject is not null && byEmail.GoogleSubject != identity.Subject)
        {
            LogGoogleAccountConflict(byEmail.Id);
            return (null, UserErrors.GoogleAccountConflict);
        }

        if (byEmail.IsEmailVerified)
        {
            byEmail.GoogleSubject = identity.Subject;
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            LogGoogleLinked(byEmail.Id);
            return (byEmail, null);
        }

        // Unverified password account. Google proves the caller owns the address, so verify it,
        // and make the existing password unusable: whoever registered it may not be the owner
        // (e.g. someone pre-registered this email). The owner can set a password via forgot-password.
        var now = DateTimeOffset.UtcNow;
        var claimed = await context.Users
            .Where(u => u.Id == byEmail.Id && u.EmailVerifiedOnUtc == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.EmailVerifiedOnUtc, now)
                .SetProperty(u => u.PasswordHash, User.UnusablePasswordHash)
                .SetProperty(u => u.GoogleSubject, identity.Subject), cancellationToken)
            .ConfigureAwait(false);

        if (claimed == 1)
        {
            // Outstanding verification links are no longer needed
            await context.EmailVerificationTokens
                .Where(t => t.UserId == byEmail.Id && t.UsedOnUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedOnUtc, now), cancellationToken)
                .ConfigureAwait(false);

            // Sessions created with the old password must not survive the takeover protection
            await context.RefreshTokens
                .Where(t => t.UserId == byEmail.Id)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);

            LogUnverifiedAccountVerifiedByGoogle(byEmail.Id);
            await OnboardAsync(byEmail.Id, byEmail.Email, byEmail.FirstName, byEmail.LastName, byEmail.LanguagePreference, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            // Verified concurrently (e.g. via the email link) - just link the Google account
            await context.Users
                .Where(u => u.Id == byEmail.Id && u.GoogleSubject == null)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.GoogleSubject, identity.Subject), cancellationToken)
                .ConfigureAwait(false);
        }

        var refreshed = await context.Users
            .AsNoTracking()
            .FirstAsync(u => u.Id == byEmail.Id, cancellationToken)
            .ConfigureAwait(false);

        return (refreshed, null);
    }

    private async Task<User?> CreateUserAsync(
        GoogleIdentity identity,
        string email,
        string language,
        CancellationToken cancellationToken)
    {
        var firstName = string.IsNullOrWhiteSpace(identity.GivenName)
            ? email.Split('@')[0]
            : identity.GivenName.Trim();

        var user = new User
        {
            Email = email,
            PasswordHash = User.UnusablePasswordHash,
            FirstName = Truncate(firstName, MaxNameLength),
            LastName = Truncate(identity.FamilyName?.Trim() ?? string.Empty, MaxNameLength),
            LanguagePreference = language is "en" ? "en" : "sv",
            EmailVerifiedOnUtc = DateTimeOffset.UtcNow,
            GoogleSubject = identity.Subject
        };

        context.Users.Add(user);

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            context.Users.Entry(user).State = EntityState.Detached;
            return null;
        }

        LogGoogleUserCreated(user.Id);
        await OnboardAsync(user.Id, user.Email, user.FirstName, user.LastName, user.LanguagePreference, cancellationToken)
            .ConfigureAwait(false);

        return user;
    }

    /// <summary>Welcome credit and emails for a newly verified account (same as the email-verification flow).</summary>
    private async Task OnboardAsync(
        Guid userId,
        string email,
        string firstName,
        string lastName,
        string language,
        CancellationToken cancellationToken)
    {
        var creditResult = await creditService
            .GrantCreditAsync(userId, RegistrationBonusSource, ct: cancellationToken)
            .ConfigureAwait(false);
        if (creditResult.IsFailure)
        {
            LogWelcomeBonusFailed(userId, creditResult.ApplicationError.Message);
        }

        var welcomeResult = await emailService
            .SendWelcomeEmailAsync(email, firstName, language, cancellationToken)
            .ConfigureAwait(false);
        if (welcomeResult.IsFailure)
        {
            LogEmailFailed(userId, welcomeResult.ApplicationError.Message);
        }

        var adminResult = await emailService
            .SendAdminNewUserNotificationAsync(email, firstName, lastName, cancellationToken)
            .ConfigureAwait(false);
        if (adminResult.IsFailure)
        {
            LogEmailFailed(userId, adminResult.ApplicationError.Message);
        }
    }

    private async Task<Result<Token>> IssueTokensAsync(User user, CancellationToken cancellationToken)
    {
        var accessTokenResult = tokenProvider.Create(user);
        if (accessTokenResult.IsFailure)
        {
            return Result.Failure<Token>(accessTokenResult.ApplicationError);
        }

        var refreshTokenResult = tokenProvider.GenerateRefreshToken();
        if (refreshTokenResult.IsFailure)
        {
            return Result.Failure<Token>(refreshTokenResult.ApplicationError);
        }

        context.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            Token = RefreshTokenHashing.Hash(refreshTokenResult.Value),
            ExpiresOnUtc = DateTimeOffset.UtcNow.AddDays(7)
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new Token(accessTokenResult.Value, refreshTokenResult.Value);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    [LoggerMessage(Level = LogLevel.Information, Message = "Created user {UserId} via Google sign-in")]
    private partial void LogGoogleUserCreated(Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Linked Google account to user {UserId}")]
    private partial void LogGoogleLinked(Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Unverified user {UserId} verified via Google sign-in; previous password invalidated")]
    private partial void LogUnverifiedAccountVerifiedByGoogle(Guid userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "User {UserId} is already linked to a different Google account")]
    private partial void LogGoogleAccountConflict(Guid userId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to grant welcome bonus credit to Google user {UserId}: {Error}")]
    private partial void LogWelcomeBonusFailed(Guid userId, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to send onboarding email for Google user {UserId}: {Error}")]
    private partial void LogEmailFailed(Guid userId, string error);
}

internal sealed class GoogleLoginCommandValidator : AbstractValidator<GoogleLoginCommand>
{
    public GoogleLoginCommandValidator()
    {
        RuleFor(x => x.IdToken).NotEmpty().MaximumLength(4096);
        RuleFor(x => x.Language).MaximumLength(10);
    }
}
