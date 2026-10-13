using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;

using Domain.Enums;
using Domain.Events;

using Microsoft.Extensions.Logging;

using SharedKernel;

namespace Application.Features.Moderation.Events;

/// <summary>
/// Queues the automated moderation review when a quiz enters the approval queue.
/// </summary>
internal sealed partial class QuizSubmittedForReviewDomainEventHandler(
    IModerationSettings settings,
    IModerationJobTrigger jobTrigger,
    ILogger<QuizSubmittedForReviewDomainEventHandler> logger
) : IDomainEventHandler<QuizSubmittedForReviewDomainEvent>
{
    public async Task Handle(QuizSubmittedForReviewDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        if (settings.Mode == ModerationMode.Off)
        {
            return;
        }

        try
        {
            await jobTrigger.TriggerQuizReviewAsync(domainEvent.QuizId).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // The quiz is already saved as pending; a failed queue just leaves it for a human.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogQueueFailed(logger, domainEvent.QuizId, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to queue moderation review for quiz {QuizId}; it stays in the admin queue")]
    private static partial void LogQueueFailed(ILogger logger, Guid quizId, Exception exception);
}
