using Application.Common.Interfaces;
using Application.Common.Models;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Application.Features.Quizzes;

/// <summary>
/// Emails the owner when a generated quiz is ready, but only if they've left the site: anyone
/// with Quizlas open polls the API every few seconds while generating and gets the in-app
/// "ready" notification instead. Admin backoffice generations and owners who turned the email
/// off under Inställningar never get one.
/// </summary>
public interface IQuizReadyNotifier
{
    Task NotifyAsync(Guid quizId, string quizTitle, Guid? ownerId, QuizGenerationExtras? extras, CancellationToken cancellationToken = default);
}

internal sealed partial class QuizReadyNotifier(
    IApplicationDbContext dbContext,
    IEmailService emailService,
    IUserPresence presence,
    TimeProvider timeProvider,
    ILogger<QuizReadyNotifier> logger
) : IQuizReadyNotifier
{
    /// <summary>
    /// A visible tab polls every ~5 s while a quiz is generating; browsers slow hidden tabs to
    /// about once a minute. No request for 30 s therefore means the page isn't being looked at.
    /// </summary>
    internal static readonly TimeSpan PresenceWindow = TimeSpan.FromSeconds(30);

    public async Task NotifyAsync(Guid quizId, string quizTitle, Guid? ownerId, QuizGenerationExtras? extras, CancellationToken cancellationToken = default)
    {
        if (ownerId is not { } userId || IsAdminGeneration(extras))
        {
            return;
        }

        if (presence.IsActive(userId, timeProvider.GetUtcNow(), PresenceWindow))
        {
            LogSkippedOnSite(logger, quizId);
            return;
        }

        var user = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Email, u.FirstName, u.LanguagePreference, u.QuizReadyEmails })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (user is null || !user.QuizReadyEmails)
        {
            return;
        }

        var result = await emailService
            .SendQuizReadyEmailAsync(user.Email, user.FirstName, quizId, quizTitle, user.LanguagePreference, cancellationToken)
            .ConfigureAwait(false);

        if (result.IsFailure)
        {
            LogEmailFailed(logger, quizId, result.ApplicationError.Message);
        }
    }

    private static bool IsAdminGeneration(QuizGenerationExtras? extras) =>
        extras is not null && (extras.PublishImmediately || extras.AddToSeason is not null || extras.PromptGuidance is not null);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Quiz {QuizId} is ready and its owner is on the site; no email")]
    private static partial void LogSkippedOnSite(ILogger logger, Guid quizId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not send the quiz-ready email for {QuizId}: {Error}")]
    private static partial void LogEmailFailed(ILogger logger, Guid quizId, string error);
}
