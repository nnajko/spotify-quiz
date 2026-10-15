namespace Application.Abstractions.Interfaces;

/// <summary>
/// Tracks the admin-triggered song year re-check job. "Updated" counts songs whose year is now
/// reliable, "NoMatch" songs that were checked but stay without a year step.
/// </summary>
public interface ISongYearRecheckStatusService : IBackfillStatusService;
