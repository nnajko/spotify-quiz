using Api.Common.Constants;
using Api.Features.Quizzes;

using Application.Abstractions.Messaging;
using Application.Common.Models;
using Application.Features.Quizzes.Commands;
using Application.Features.Quizzes.Queries;
using Application.Features.Trivia.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminGenerateQuizRequest
{
    public IReadOnlyList<string>? PlaylistUrls { get; init; }
    public string? PlaylistUrl { get; init; }

    /// <summary>"Festive", "Classic" (default) or "Nerdy".</summary>
    public string? Style { get; init; }

    /// <summary>"Short", "Medium" or "Long". Omitted means Medium.</summary>
    public string? Length { get; init; }

    /// <summary>Optional season slug that themes the prompt.</summary>
    public string? Theme { get; init; }

    /// <summary>Optional extra instructions for the AI, max 1000 characters.</summary>
    public string? PromptGuidance { get; init; }

    /// <summary>Optional season slug whose page the quiz is added to.</summary>
    public string? AddToSeason { get; init; }

    /// <summary>Publish the quiz as soon as it's generated.</summary>
    public bool PublishImmediately { get; init; }

    /// <summary>"Music" (default, from playlists) or "Trivia" (from <see cref="Topic"/>).</summary>
    public string? Kind { get; init; }

    /// <summary>Topic for a trivia quiz.</summary>
    public string? Topic { get; init; }
}

public sealed class AdminGenerateQuizResponse
{
    public required string Identifier { get; init; }
    public Guid? QuizId { get; init; }
}

public sealed class PreviewQuizPromptRequest
{
    public string? Style { get; init; }
    public string? Theme { get; init; }
    public string? PromptGuidance { get; init; }

    /// <summary>Set to preview the trivia prompt for this topic instead of the music prompt.</summary>
    public string? Topic { get; init; }
}

/// <summary>
/// Backoffice generation: no credits, the quiz is a Quizlas system quiz, and the admin can add
/// prompt guidance, a theme, a season and publish straight away.
/// </summary>
public sealed class AdminGenerateQuizEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/quizzes/generate")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        group.MapPost("", async (
                AdminGenerateQuizRequest request,
                ICommandHandler<GenerateQuizCommand, JobInstance> handler,
                ICommandHandler<GenerateTriviaQuizCommand, JobInstance> triviaHandler) =>
            {
                if (string.Equals(request.Kind, "Trivia", StringComparison.OrdinalIgnoreCase))
                {
                    var trivia = await triviaHandler.Handle(new GenerateTriviaQuizCommand
                    {
                        Topic = request.Topic ?? string.Empty,
                        Style = GenerateQuizEndpoint.ParseStyle(request.Style),
                        Length = GenerateQuizEndpoint.ParseLength(request.Length) ?? Domain.Enums.QuizLength.Medium,
                        Theme = Normalize(request.Theme),
                        PromptGuidance = Normalize(request.PromptGuidance),
                        AddToSeason = Normalize(request.AddToSeason),
                        PublishImmediately = request.PublishImmediately,
                        SystemOwned = true
                    }, CancellationToken.None).ConfigureAwait(false);

                    return trivia.IsFailure
                        ? Results.BadRequest(trivia.ApplicationError)
                        : Results.Ok(new AdminGenerateQuizResponse { Identifier = trivia.Value.Identifier, QuizId = trivia.Value.QuizId });
                }

                var command = new GenerateQuizCommand
                {
                    PlaylistUrl = request.PlaylistUrl,
                    PlaylistUrls = request.PlaylistUrls,
                    Style = GenerateQuizEndpoint.ParseStyle(request.Style),
                    Length = GenerateQuizEndpoint.ParseLength(request.Length) ?? Domain.Enums.QuizLength.Medium,
                    Theme = Normalize(request.Theme),
                    PromptGuidance = Normalize(request.PromptGuidance),
                    AddToSeason = Normalize(request.AddToSeason),
                    PublishImmediately = request.PublishImmediately,
                    SystemOwned = true
                };

                var result = await handler.Handle(command, CancellationToken.None).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(new AdminGenerateQuizResponse
                    {
                        Identifier = result.Value.Identifier,
                        QuizId = result.Value.QuizId
                    });
            })
            .Produces<AdminGenerateQuizResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminGenerateQuiz");

        group.MapPost("prompt-preview", async (
                PreviewQuizPromptRequest request,
                IQueryHandler<PreviewQuizPromptQuery, QuizPromptPreviewDto> handler,
                CancellationToken cancellationToken) =>
            {
                var query = new PreviewQuizPromptQuery
                {
                    Style = GenerateQuizEndpoint.ParseStyle(request.Style),
                    Theme = Normalize(request.Theme),
                    PromptGuidance = Normalize(request.PromptGuidance),
                    Topic = Normalize(request.Topic)
                };
                var result = await handler.Handle(query, cancellationToken).ConfigureAwait(false);
                return result.IsFailure ? Results.BadRequest(result.ApplicationError) : Results.Ok(result.Value);
            })
            .Produces<QuizPromptPreviewDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminPreviewQuizPrompt");
    }

    private static string? Normalize(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
