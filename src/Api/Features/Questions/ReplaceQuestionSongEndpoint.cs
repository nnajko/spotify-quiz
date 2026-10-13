using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Questions.Commands;

using Carter;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.Questions;

public sealed class ReplaceQuestionSongEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/quizzes/{id:guid}/questions/{questionId:guid}/replace-song", async (
                Guid id,
                Guid questionId,
                ICommandHandler<ReplaceQuestionSongCommand, QuestionDto> handler,
                CancellationToken cancellationToken) =>
            {
                var command = new ReplaceQuestionSongCommand { QuizId = id, QuestionId = questionId };
                var result = await handler.Handle(command, cancellationToken).ConfigureAwait(false);
                if (result.IsSuccess)
                {
                    return Results.Ok(result.Value);
                }

                return result.ApplicationError.Code == QuizErrors.NotFound.Code
                    ? Results.NotFound(result.ApplicationError)
                    : Results.BadRequest(result.ApplicationError);
            })
            .WithTags(Tags.Questions)
            .Produces<QuestionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .RequireAuthorization()
            .WithName("ReplaceQuestionSong");
    }
}
