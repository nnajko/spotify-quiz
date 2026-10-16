using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Trivia.Commands;

using Carter;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.Trivia;

public sealed class UpdateTriviaQuestionRequest
{
    public required string Text { get; init; }
    public required string CorrectAnswer { get; init; }
    public required IReadOnlyList<string> WrongAnswers { get; init; }
}

public sealed class ReorderTriviaQuestionsRequest
{
    public required IReadOnlyList<Guid> QuestionIds { get; init; }
}

/// <summary>Editor endpoints for trivia (multiple-choice) questions. Owner or admin.</summary>
public sealed class TriviaQuestionEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/trivia-questions")
            .WithTags(Tags.Questions)
            .RequireAuthorization();

        group.MapPut("{id:guid}", async (Guid id, UpdateTriviaQuestionRequest request, ICommandHandler<UpdateTriviaQuestionCommand, QuestionDto> handler) =>
            {
                var result = await handler.Handle(new UpdateTriviaQuestionCommand
                {
                    Id = id,
                    Text = request.Text,
                    CorrectAnswer = request.CorrectAnswer,
                    WrongAnswers = request.WrongAnswers ?? []
                }).ConfigureAwait(false);
                return ToResult(result);
            })
            .Produces<QuestionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName("UpdateTriviaQuestion");

        group.MapPost("{id:guid}/regenerate", async (Guid id, ICommandHandler<RegenerateTriviaQuestionCommand, QuestionDto> handler) =>
                ToResult(await handler.Handle(new RegenerateTriviaQuestionCommand { Id = id }).ConfigureAwait(false)))
            .Produces<QuestionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName("RegenerateTriviaQuestion");

        group.MapDelete("{id:guid}", async (Guid id, ICommandHandler<DeleteTriviaQuestionCommand> handler) =>
            {
                var result = await handler.Handle(new DeleteTriviaQuestionCommand { Id = id }).ConfigureAwait(false);
                return result.IsSuccess ? Results.NoContent() : ErrorResult(result.ApplicationError);
            })
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName("DeleteTriviaQuestion");

        app.MapPut("api/sections/{sectionId:guid}/trivia-order", async (Guid sectionId, ReorderTriviaQuestionsRequest request, ICommandHandler<ReorderTriviaQuestionsCommand> handler) =>
            {
                var result = await handler.Handle(new ReorderTriviaQuestionsCommand
                {
                    SectionId = sectionId,
                    QuestionIds = request.QuestionIds ?? []
                }).ConfigureAwait(false);
                return result.IsSuccess ? Results.NoContent() : ErrorResult(result.ApplicationError);
            })
            .WithTags(Tags.Questions)
            .RequireAuthorization()
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("ReorderTriviaQuestions");
    }

    private static IResult ToResult(Result<QuestionDto> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : ErrorResult(result.ApplicationError);

    private static IResult ErrorResult(ApplicationError error) =>
        error.Code == QuestionErrors.NotFound.Code || error.Code == SectionErrors.NotFound.Code
            ? Results.NotFound(error)
            : Results.BadRequest(error);
}
