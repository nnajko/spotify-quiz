using Application.Abstractions.Interfaces;
using Application.Common.DTOs;

namespace Infrastructure.Services;

internal sealed class BackfillStatusService : IBackfillStatusService
{
    // Single mutex protects all state mutations. Status reads are cheap because we always
    // produce a fresh immutable DTO under the lock.
    private readonly Lock _gate = new();
    private BackfillStatusDto _status = new() { State = BackfillState.Idle };

    public BackfillStatusDto GetStatus()
    {
        lock (_gate)
        {
            return _status;
        }
    }

    public bool TryStart(int total)
    {
        lock (_gate)
        {
            if (_status.State == BackfillState.Running)
            {
                return false;
            }

            _status = new BackfillStatusDto
            {
                State = BackfillState.Running,
                StartedAt = DateTimeOffset.UtcNow,
                CompletedAt = null,
                Total = total,
                Processed = 0,
                Updated = 0,
                NoMatch = 0,
                ErrorMessage = null
            };
            return true;
        }
    }

    public void ReportProgress(int processedDelta, int updatedDelta, int noMatchDelta)
    {
        lock (_gate)
        {
            if (_status.State != BackfillState.Running)
            {
                return;
            }

            _status = _status with
            {
                Processed = _status.Processed + processedDelta,
                Updated = _status.Updated + updatedDelta,
                NoMatch = _status.NoMatch + noMatchDelta
            };
        }
    }

    public void Complete()
    {
        lock (_gate)
        {
            if (_status.State != BackfillState.Running)
            {
                return;
            }

            _status = _status with
            {
                State = BackfillState.Completed,
                CompletedAt = DateTimeOffset.UtcNow
            };
        }
    }

    public void Fail(string errorMessage)
    {
        lock (_gate)
        {
            _status = _status with
            {
                State = BackfillState.Failed,
                CompletedAt = DateTimeOffset.UtcNow,
                ErrorMessage = errorMessage
            };
        }
    }
}
