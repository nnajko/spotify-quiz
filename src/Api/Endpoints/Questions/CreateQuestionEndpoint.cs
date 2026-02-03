using Api.Common.Constants;
using Api.Contracts.Questions;

using Application.Abstractions.Messaging;
using Application.Features.Questions.Commands;

using Carter;

using Domain.Common;
using Domain.Entities;

using SharedKernel;

namespace Api.Endpoints.Questions;

internal sealed class CreateQuestionEndpoint : ICarterModule
{
    public const string ModuleName = "CreateQuestion";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/questions", async (
                CreateQuestionRequest request,
                ICommandHandler<CreateQuestionCommand, Question> commandHandler) =>
            {
                var command = new CreateQuestionCommand
                {
                    SongId = request.SongId, Question = request.Question, Answer = request.Answer
                };

                var result = await commandHandler.Handle(command, CancellationToken.None).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Questions)
            .Produces<Question>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName(ModuleName);
    }
}