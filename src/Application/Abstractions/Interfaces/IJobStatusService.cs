namespace Application.Abstractions.Interfaces;

/// <summary>
/// Represents a pending quiz generation job.
/// </summary>
public sealed record PendingQuiz
{
    public required Guid QuizId { get; init; }
    public required Guid OwnerId { get; init; }
    public required DateTimeOffset StartedAt { get; init; }
    public required string Phase { get; init; }
}

/// <summary>
/// Service for querying job status information.
/// </summary>
public interface IJobStatusService
{
    /// <summary>
    /// Gets all pending quiz generation jobs for a specific user.
    /// </summary>
    Task<IReadOnlyList<PendingQuiz>> GetPendingQuizzesForUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Gets all pending quiz generation jobs across all users. Admin use only.
    /// </summary>
    Task<IReadOnlyList<PendingQuiz>> GetAllPendingQuizzesAsync(CancellationToken ct = default);

    /// <summary>
    /// Creates a new quiz generation status record.
    /// </summary>
    Task SetStatusAsync(Guid quizId, Guid ownerId, CancellationToken ct = default);

    /// <summary>
    /// Updates the phase of an active quiz generation status. Returns false if the status no
    /// longer exists or has already failed (the job should then stop).
    /// </summary>
    Task<bool> UpdatePhaseAsync(Guid quizId, string phase, CancellationToken ct = default);

    /// <summary>
    /// Marks a quiz generation as completed and removes the status record.
    /// </summary>
    Task MarkCompletedAsync(Guid quizId, CancellationToken ct = default);

    /// <summary>
    /// Marks an active quiz generation as failed. Returns false if it was already failed or
    /// completed, in which case the caller must not refund the credit.
    /// </summary>
    Task<bool> MarkFailedAsync(Guid quizId, string? errorMessage = null, CancellationToken ct = default);
}