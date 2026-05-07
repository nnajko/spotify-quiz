using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuickSong.Queries;

/// <summary>
/// Returns a single random song that has a usable preview URL. Used by the /quick-play
/// game mode. Optional <see cref="ExcludeIds"/> avoids repeats within a session.
/// </summary>
public sealed record GetRandomQuickSongQuery(IReadOnlyList<Guid>? ExcludeIds = null)
    : IQuery<SongDto>;

internal sealed class GetRandomQuickSongQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetRandomQuickSongQuery, SongDto>
{
    public async Task<Result<SongDto>> Handle(GetRandomQuickSongQuery query, CancellationToken cancellationToken = default)
    {
        var pool = context.Songs
            .AsNoTracking()
            .Where(s => s.PreviewUrl != null);

        if (query.ExcludeIds is { Count: > 0 })
        {
            // Materialize once so EF doesn't capture the IReadOnlyList directly.
            var excluded = query.ExcludeIds.ToArray();
            pool = pool.Where(s => !excluded.Contains(s.Id));
        }

        // EF.Functions.Random translates to Postgres RANDOM() — fine for the song table size.
        var song = await pool
            .OrderBy(_ => EF.Functions.Random())
            .Select(s => new SongDto
            {
                Id = s.Id,
                Identifier = s.Identifier,
                Title = s.Title,
                Artist = s.Artist,
                Album = s.Album,
                Year = s.Year,
                PreviewUrl = s.PreviewUrl
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (song is null)
        {
            return Result.Failure<SongDto>(SongErrors.NotFound);
        }

        return song;
    }
}
