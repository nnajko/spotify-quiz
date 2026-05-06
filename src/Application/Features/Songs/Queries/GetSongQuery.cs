using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.Queries;

public sealed record GetSongQuery : IQuery<SongDto>
{
    public required Guid Id { get; init; }
}

internal sealed class GetSongQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetSongQuery, SongDto>
{
    public async Task<Result<SongDto>> Handle(GetSongQuery query, CancellationToken cancellationToken = default)
    {
        var song = await context.Songs
            .AsNoTracking()
            .Where(x => x.Id == query.Id)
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
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return song ?? Result.Failure<SongDto>(SongErrors.NotFound);
    }
}