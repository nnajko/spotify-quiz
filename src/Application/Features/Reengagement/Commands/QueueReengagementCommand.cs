using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;

using FluentValidation;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Reengagement.Commands;

/// <summary>
/// Queues every currently matching user for the re-engagement email. The Quartz job sends the
/// queue in paced batches. Users already in the queue (from any earlier run) are never re-added.
/// </summary>
public sealed record QueueReengagementCommand : ICommand<QueueReengagementResultDto>
{
    public required DateTimeOffset Since { get; init; }
}

internal sealed partial class QueueReengagementCommandHandler(
    IApplicationDbContext context,
    ILogger<QueueReengagementCommandHandler> logger
) : ICommandHandler<QueueReengagementCommand, QueueReengagementResultDto>
{
    public async Task<Result<QueueReengagementResultDto>> Handle(QueueReengagementCommand command, CancellationToken cancellationToken = default)
    {
        var userIds = await ReengagementCandidates.Query(context, command.Since)
            .Select(c => c.UserId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (userIds.Count == 0)
        {
            return Result.Failure<QueueReengagementResultDto>(ReengagementErrors.NothingToQueue);
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var userId in userIds)
        {
            context.ReengagementRecipients.Add(new ReengagementRecipient
            {
                UserId = userId,
                QueuedOnUtc = now
            });
        }

        // The unique index on UserId makes a concurrent double-queue fail instead of duplicating
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        LogQueued(userIds.Count, command.Since);

        return new QueueReengagementResultDto { Queued = userIds.Count };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Queued {Count} unverified users for re-engagement (since {Since})")]
    private partial void LogQueued(int count, DateTimeOffset since);
}

internal sealed class QueueReengagementCommandValidator : AbstractValidator<QueueReengagementCommand>
{
    public QueueReengagementCommandValidator()
    {
        RuleFor(x => x.Since)
            .LessThanOrEqualTo(_ => DateTimeOffset.UtcNow)
            .WithMessage("The date cannot be in the future.");
    }
}
