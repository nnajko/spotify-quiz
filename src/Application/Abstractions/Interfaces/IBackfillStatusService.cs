using Application.Common.DTOs;

namespace Application.Abstractions.Interfaces;

/// <summary>
/// Tracks the state of the song-preview backfill job. Singleton-scoped: state lives in
/// memory only, which is fine — the job is admin-triggered and short-lived enough that
/// a process restart wiping the status is acceptable (you can just re-trigger).
/// </summary>
public interface IBackfillStatusService
{
    BackfillStatusDto GetStatus();

    /// <summary>Attempt to mark the job as Running. Returns false if already running.</summary>
    bool TryStart(int total);

    void ReportProgress(int processedDelta, int updatedDelta, int noMatchDelta);

    void Complete();

    void Fail(string errorMessage);
}
