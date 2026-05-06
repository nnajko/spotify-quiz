using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Songs.Queries;

public sealed record GetSongsQuery : IQuery<IReadOnlyList<SongDto>>;

internal sealed class GetSongsQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetSongsQuery, IReadOnlyList<SongDto>>
{
    public async Task<Result<IReadOnlyList<SongDto>>> Handle(GetSongsQuery query, CancellationToken cancellationToken = default)
    {
        var songs = await context.Songs
            .AsNoTracking()
            .Select(x => new SongDto
            {
                Id = x.Id,
                Identifier = x.Identifier,
                Title = x.Title,
                Artist = x.Artist,
                Album = x.Album,
                Year = x.Year,
                PreviewUrl = x.PreviewUrl
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return songs;
    }
}