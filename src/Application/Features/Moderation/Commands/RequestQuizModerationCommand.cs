using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Moderation.Commands;

/// <summary>
/// Queues a fresh automated review of a pending quiz, e.g. after changing the word list.
/// Admin only (enforced at the endpoint).
/// </summary>
public sealed record RequestQuizModerationCommand : ICommand
{
    public required Guid QuizId { get; init; }
}

internal sealed class RequestQuizModerationCommandHandler(
    IApplicationDbContext context,
    IModerationSettings settings,
    IModerationJobTrigger jobTrigger
) : ICommandHandler<RequestQuizModerationCommand>
{
    public async Task<Result> Handle(RequestQuizModerationCommand command, CancellationToken cancellationToken = default)
    {
        if (settings.Mode == ModerationMode.Off)
        {
            return Result.Failure(ModerationErrors.ModerationOff);
        }

        var status = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == command.QuizId)
            .Select(q => (PublicationStatus?)q.PublicationStatus)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (status is null)
        {
            return Result.Failure(QuizErrors.NotFound);
        }

        if (status != PublicationStatus.PendingApproval)
        {
            return Result.Failure(QuizErrors.NotPending);
        }

        await jobTrigger.TriggerQuizReviewAsync(command.QuizId).ConfigureAwait(false);
        return Result.Success();
    }
}
