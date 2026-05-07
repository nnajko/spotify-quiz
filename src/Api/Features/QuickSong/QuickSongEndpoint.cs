using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.QuickSong.Queries;

using Carter;

using Microsoft.AspNetCore.RateLimiting;

using SharedKernel;

namespace Api.Features.QuickSong;

public sealed class QuickSongEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Public endpoint: anonymous players are explicitly allowed.
        app.MapGet("api/quick-song/random", async (
                string? excludeIds,
                IQueryHandler<GetRandomQuickSongQuery, SongDto> handler,
                CancellationToken cancellationToken) =>
            {
                IReadOnlyList<Guid>? parsedExcludes = null;
                if (!string.IsNullOrWhiteSpace(excludeIds))
                {
                    var ids = excludeIds
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Select(s => Guid.TryParse(s, out var g) ? g : (Guid?)null)
                        .Where(g => g.HasValue)
                        .Select(g => g!.Value)
                        .ToArray();
                    if (ids.Length > 0)
                    {
                        parsedExcludes = ids;
                    }
                }

                var result = await handler.Handle(new GetRandomQuickSongQuery(parsedExcludes), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Songs)
            .Produces<SongDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("GetRandomQuickSong");
    }
}
