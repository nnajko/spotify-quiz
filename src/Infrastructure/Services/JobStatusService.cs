using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services;

internal sealed class JobStatusService(IApplicationDbContext dbContext) : IJobStatusService
{
    private static readonly GenerationPhase[] ActivePhases =
    [
        GenerationPhase.Queued,
        GenerationPhase.ProcessingSongs,
        GenerationPhase.GeneratingQuiz
    ];

    public async Task<IReadOnlyList<PendingQuiz>> GetPendingQuizzesForUserAsync(Guid userId, CancellationToken ct = default)
    {
        return await dbContext.QuizGenerationStatuses
            .Where(s => s.OwnerId == userId && ActivePhases.Contains(s.Phase))
            .OrderByDescending(s => s.StartedAt)
            .Select(s => new PendingQuiz
            {
                QuizId = s.QuizId,
                OwnerId = s.OwnerId,
                StartedAt = s.StartedAt,
                Phase = s.Phase.ToString()
            })
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PendingQuiz>> GetAllPendingQuizzesAsync(CancellationToken ct = default)
    {
        return await dbContext.QuizGenerationStatuses
            .Where(s => ActivePhases.Contains(s.Phase))
            .OrderByDescending(s => s.StartedAt)
            .Select(s => new PendingQuiz
            {
                QuizId = s.QuizId,
                OwnerId = s.OwnerId,
                StartedAt = s.StartedAt,
                Phase = s.Phase.ToString()
            })
            .ToListAsync(ct)
            .ConfigureAwait(false);
    }

    public async Task SetStatusAsync(Guid quizId, Guid ownerId, CancellationToken ct = default)
    {
        var status = new QuizGenerationStatus
        {
            QuizId = quizId,
            OwnerId = ownerId,
            Phase = GenerationPhase.Queued,
            StartedAt = DateTimeOffset.UtcNow
        };

        dbContext.QuizGenerationStatuses.Add(status);
        await dbContext.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    public async Task<bool> UpdatePhaseAsync(Guid quizId, string phase, CancellationToken ct = default)
    {
        if (!Enum.TryParse<GenerationPhase>(phase, out var parsedPhase))
        {
            return false;
        }

        // Atomic conditional update: never move a row out of Failed. The stuck-job sweeper may
        // already have failed it and refunded the credit, so the job must stop.
        var updated = await dbContext.QuizGenerationStatuses
            .Where(s => s.QuizId == quizId && ActivePhases.Contains(s.Phase))
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.Phase, parsedPhase), ct)
            .ConfigureAwait(false);

        return updated == 1;
    }

    public async Task MarkCompletedAsync(Guid quizId, CancellationToken ct = default)
    {
        var status = await dbContext.QuizGenerationStatuses
            .FindAsync([quizId], ct)
            .ConfigureAwait(false);

        if (status is null) return;

        dbContext.QuizGenerationStatuses.Remove(status);
        await dbContext.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    public async Task<bool> MarkFailedAsync(Guid quizId, string? errorMessage = null, CancellationToken ct = default)
    {
        var completedAt = DateTimeOffset.UtcNow;

        // Atomic conditional update: only an active row can fail. Returns false when the row is
        // already Failed or gone (completed), so callers refund at most once and never refund a
        // quiz that was saved.
        var updated = await dbContext.QuizGenerationStatuses
            .Where(s => s.QuizId == quizId && ActivePhases.Contains(s.Phase))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(s => s.Phase, GenerationPhase.Failed)
                    .SetProperty(s => s.CompletedAt, completedAt)
                    .SetProperty(s => s.ErrorMessage, errorMessage),
                ct)
            .ConfigureAwait(false);

        return updated == 1;
    }
}