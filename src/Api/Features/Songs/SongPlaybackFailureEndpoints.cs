using Api.Common.Constants;
using Api.Common.Extensions;

using Application.Abstractions.Messaging;
using Application.Features.Songs.PlaybackFailures;

using Carter;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.Songs;

public sealed class ReportPlaybackFailureRequest
{
    /// <summary>The clip's address; the query string is ignored.</summary>
    public string? PreviewUrl { get; init; }
    public required string ErrorType { get; init; }
    public required string Source { get; init; }
}

/// <summary>
/// Anonymous reports of preview clips that wouldn't play, and the admin overview with its fixes.
/// </summary>
public sealed class SongPlaybackFailureEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/songs/{id:guid}/playback-failures",
                (Guid id, ReportPlaybackFailureRequest request, HttpContext http, ICommandHandler<ReportSongPlaybackFailureCommand> handler, CancellationToken ct) =>
                    Report(id, request, http, handler, ct))
            .WithTags(Tags.Songs)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("ReportSongPlaybackFailure");

        // For pages that only know the clip's address (live games, the TV): the song is found by it
        app.MapPost("api/songs/playback-failures",
                (ReportPlaybackFailureRequest request, HttpContext http, ICommandHandler<ReportSongPlaybackFailureCommand> handler, CancellationToken ct) =>
                    Report(null, request, http, handler, ct))
            .WithTags(Tags.Songs)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("ReportPlaybackFailureByUrl");

        var admin = app.MapGroup("api/admin/song-failures")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        admin.MapGet("", async (int? days, int? page, int? pageSize, IQueryHandler<GetSongPlaybackFailuresQuery, SongPlaybackFailuresPage> handler, CancellationToken ct) =>
            {
                var result = await handler
                    .Handle(new GetSongPlaybackFailuresQuery { Days = days ?? 7, Page = page ?? 1, PageSize = pageSize ?? 25 }, ct)
                    .ConfigureAwait(false);
                return result.IsFailure ? Results.BadRequest(result.ApplicationError) : Results.Ok(result.Value);
            })
            .Produces<SongPlaybackFailuresPage>()
            .WithName("AdminGetSongPlaybackFailures");

        admin.MapGet("{songId:guid}/quizzes", async (Guid songId, IQueryHandler<GetSongQuizzesQuery, IReadOnlyList<SongQuizDto>> handler, CancellationToken ct) =>
            {
                var result = await handler.Handle(new GetSongQuizzesQuery(songId), ct).ConfigureAwait(false);
                return result.IsFailure ? Results.BadRequest(result.ApplicationError) : Results.Ok(result.Value);
            })
            .Produces<IReadOnlyList<SongQuizDto>>()
            .WithName("AdminGetSongQuizzes");

        MapAction(admin, "refresh-preview", SongPlaybackAction.RefreshPreview);
        MapAction(admin, "remove-preview", SongPlaybackAction.RemovePreview);
        MapAction(admin, "resolve", SongPlaybackAction.Resolve);
    }

    private static void MapAction(RouteGroupBuilder group, string route, SongPlaybackAction action) =>
        group.MapPost($"{{songId:guid}}/{route}", async (Guid songId, ICommandHandler<SongPlaybackActionCommand, SongPlaybackActionResult> handler, CancellationToken ct) =>
            {
                var result = await handler.Handle(new SongPlaybackActionCommand(songId, action), ct).ConfigureAwait(false);
                if (result.IsSuccess)
                {
                    return Results.Ok(result.Value);
                }

                return result.ApplicationError == SongErrors.NotFound
                    ? Results.NotFound(result.ApplicationError)
                    : Results.BadRequest(result.ApplicationError);
            })
            .Produces<SongPlaybackActionResult>()
            .WithName($"AdminSongPlayback-{route}");

    private static async Task<IResult> Report(
        Guid? songId,
        ReportPlaybackFailureRequest request,
        HttpContext http,
        ICommandHandler<ReportSongPlaybackFailureCommand> handler,
        CancellationToken ct)
    {
        var command = new ReportSongPlaybackFailureCommand
        {
            SongId = songId,
            PreviewUrl = request.PreviewUrl,
            ErrorType = request.ErrorType,
            Source = request.Source,
            ClientIp = http.GetClientIp()
        };

        var result = await handler.Handle(command, ct).ConfigureAwait(false);
        return result.IsFailure ? Results.BadRequest(result.ApplicationError) : Results.NoContent();
    }
}
