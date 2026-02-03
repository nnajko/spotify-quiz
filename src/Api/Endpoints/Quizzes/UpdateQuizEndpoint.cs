using Api.Common.Constants;
using Api.Contracts.Quizzes;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Endpoints.Quizzes;

internal sealed class UpdateQuizEndpoint : ICarterModule
{
    public const string ModuleName = "UpdateQuiz";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPut("api/quizzes/{id}",
                async (
                    Guid id,
                    UpdateQuizRequest request,
                    ICommandHandler<UpdateQuizCommand, QuizDto> commandHandler
                ) =>
                {
                    var command = new UpdateQuizCommand
                    {
                        Id = id,
                        Title = request.Title,
                        Description = request.Description,
                        DecisiveQuestion = request.DecisiveQuestion,
                        DecisiveAnswer = request.DecisiveAnswer
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Quizzes)
            .Produces<QuizDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName(ModuleName);
    }
}
