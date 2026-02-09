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
    /// Updates the phase of an existing quiz generation status.
    /// </summary>
    Task UpdatePhaseAsync(Guid quizId, string phase, CancellationToken ct = default);

    /// <summary>
    /// Marks a quiz generation as completed and removes the status record.
    /// </summary>
    Task MarkCompletedAsync(Guid quizId, CancellationToken ct = default);

    /// <summary>
    /// Marks a quiz generation as failed.
    /// </summary>
    Task MarkFailedAsync(Guid quizId, string? errorMessage = null, CancellationToken ct = default);
}
