namespace Application.Common.Interfaces;

/// <summary>
/// Pacing and token settings for the re-engagement email campaign.
/// </summary>
public interface IReengagementSettings
{
    /// <summary>
    /// Maximum emails sent per batch.
    /// </summary>
    int BatchSize { get; }

    /// <summary>
    /// Minimum minutes between the start of two batches.
    /// </summary>
    int BatchIntervalMinutes { get; }

    /// <summary>
    /// Send attempts per recipient before it is marked as failed.
    /// </summary>
    int MaxAttempts { get; }

    /// <summary>
    /// How long the fresh verification link is valid.
    /// </summary>
    int TokenValidityDays { get; }
}
