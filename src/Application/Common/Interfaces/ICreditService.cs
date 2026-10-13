using Domain.Entities;

using SharedKernel;

namespace Application.Common.Interfaces;

/// <summary>
/// Service for managing user credits for quiz generation.
/// </summary>
public interface ICreditService
{
    /// <summary>
    /// Gets the number of available (unused, non-expired) credits for a user.
    /// </summary>
    Task<int> GetAvailableCreditsAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Gets detailed information about a user's available credits.
    /// </summary>
    Task<IReadOnlyList<Credit>> GetAvailableCreditsDetailedAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Uses one credit for quiz generation. Returns the used credit on success.
    /// Uses FIFO ordering - oldest credit (closest to expiration) is used first.
    /// Serialized per user, and re-checks the generation rate limit atomically with the consumption.
    /// </summary>
    /// <param name="rateLimitMinutes">Minimum minutes since the last generation; 0 disables the check.</param>
    Task<Result<Credit>> UseCreditAsync(Guid userId, Guid quizId, int rateLimitMinutes, CancellationToken ct = default);

    /// <summary>
    /// Refunds a credit that was used for a failed quiz generation.
    /// </summary>
    Task<Result> RefundCreditAsync(Guid userId, Guid quizId, CancellationToken ct = default);

    /// <summary>
    /// Grants a new credit to a user.
    /// </summary>
    /// <param name="userId">The user to grant the credit to.</param>
    /// <param name="source">Source of the credit (e.g., "registration_bonus", "purchase", "admin_grant").</param>
    /// <param name="externalReference">Optional external reference (e.g., Stripe payment ID).</param>
    Task<Result<Credit>> GrantCreditAsync(
        Guid userId,
        string source,
        string? externalReference = null,
        CancellationToken ct = default);

    /// <summary>
    /// Grants several credits in a single SaveChanges, so either all are granted or none.
    /// </summary>
    Task<Result<IReadOnlyList<Credit>>> GrantCreditsAsync(
        Guid userId,
        string source,
        int count,
        string? externalReference = null,
        CancellationToken ct = default);

    /// <summary>
    /// Gets the timestamp of the user's last quiz generation (for rate limiting).
    /// </summary>
    Task<DateTimeOffset?> GetLastQuizGenerationTimeAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Checks if a user can generate a quiz (has credits and is not rate limited).
    /// </summary>
    /// <param name="userId">The user ID to check.</param>
    /// <param name="rateLimitMinutes">Rate limit in minutes between generations.</param>
    Task<Result> CanGenerateQuizAsync(Guid userId, int rateLimitMinutes = 30, CancellationToken ct = default);

    /// <summary>
    /// Gets the maximum number of songs allowed per quiz for a user.
    /// Free-tier users (only ever granted registration bonus credits) are capped lower
    /// than users who have ever paid (purchase, admin grant, or refund credits).
    /// </summary>
    Task<int> GetMaxSongsPerQuizAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Removes a specified number of credits from a user (admin only).
    /// Removes the oldest (closest to expiration) unused credits first.
    /// </summary>
    /// <param name="userId">The user to remove credits from.</param>
    /// <param name="count">The number of credits to remove.</param>
    /// <returns>The number of credits actually removed (may be less if user had fewer credits).</returns>
    Task<Result<int>> RemoveCreditsAsync(Guid userId, int count, CancellationToken ct = default);
}