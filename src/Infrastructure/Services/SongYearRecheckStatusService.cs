using Application.Abstractions.Interfaces;

namespace Infrastructure.Services;

/// <summary>Separate in-memory status for the song year re-check, same semantics as the preview backfill.</summary>
internal sealed class SongYearRecheckStatusService : BackfillStatusService, ISongYearRecheckStatusService;
