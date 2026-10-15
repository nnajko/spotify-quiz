using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.Models;
using Application.Features.Quizzes.Commands;

using Carter;

using Domain.Enums;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class GenerateQuizRequest
{
    public IReadOnlyList<Guid>? SongIds { get; init; }
    public IReadOnlyList<string>? SpotifyTrackIds { get; init; }
    public string? PlaylistUrl { get; init; }
    public IReadOnlyList<string>? PlaylistUrls { get; init; }

    /// <summary>"Festive", "Classic" (default) or "Nerdy".</summary>
    public string? Style { get; init; }

    /// <summary>"Short" (10), "Medium" (15) or "Long" (25). Omitted means the default for the user's tier.</summary>
    public string? Length { get; init; }

    /// <summary>Optional season slug, e.g. "julquiz".</summary>
    public string? Theme { get; init; }
}

public sealed class JobResponse
{
    public required string Identifier { get; init; }
}

public sealed class GenerateQuizEndpoint : ICarterModule
{
    public const string ModuleName = "CreateQuiz";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/quizzes/generate", async (
                GenerateQuizRequest request,
                ICommandHandler<GenerateQuizCommand, JobInstance> commandHandler) =>
            {
                var command = new GenerateQuizCommand
                {
                    SongIds = request.SongIds,
                    SpotifyTrackIds = request.SpotifyTrackIds,
                    PlaylistUrl = request.PlaylistUrl,
                    PlaylistUrls = request.PlaylistUrls,
                    Style = ParseStyle(request.Style),
                    Length = ParseLength(request.Length),
                    Theme = request.Theme
                };

                var result = await commandHandler.Handle(command, CancellationToken.None).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(new JobResponse
                    {
                        Identifier = result.Value.Identifier
                    });
            })
            .WithTags(Tags.Quizzes)
            .Produces<JobResponse>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization()
            .WithName(ModuleName);
    }

    // Missing means Classic. Unknown names (and numbers) map to an undefined enum value so the
    // validator rejects them with the usual 400 + validation error.
    internal static QuizStyle ParseStyle(string? style) =>
        string.IsNullOrWhiteSpace(style)
            ? QuizStyle.Classic
            : Enum.TryParse<QuizStyle>(style, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(style, out _)
                ? parsed
                : (QuizStyle)(-1);

    internal static QuizLength? ParseLength(string? length) =>
        string.IsNullOrWhiteSpace(length)
            ? null
            : Enum.TryParse<QuizLength>(length, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(length, out _)
                ? parsed
                : (QuizLength)(-1);
}