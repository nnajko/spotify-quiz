using Api.Common.Constants;
using Api.Contracts.Common;
using Api.Contracts.Quizzes;

using Application.Abstractions.Messaging;
using Application.Common.Models;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Endpoints.Quizzes;

public class GenerateQuizEndpoint : ICarterModule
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
                    SongIds = request.SongIds.AsReadOnly()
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
            .WithName(ModuleName);
    }
}