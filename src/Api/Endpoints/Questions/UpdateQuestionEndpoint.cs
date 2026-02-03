using Api.Common.Constants;
using Api.Contracts.Questions;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Questions.Commands;

using Carter;

using SharedKernel;

namespace Api.Endpoints.Questions;

internal sealed class UpdateQuestionEndpoint : ICarterModule
{
    public const string ModuleName = "UpdateQuestion";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPut("api/questions/{id}",
                async (
                    Guid id,
                    UpdateQuestionRequest request,
                    ICommandHandler<UpdateQuestionCommand, QuestionDto> commandHandler
                ) =>
                {
                    var command = new UpdateQuestionCommand
                    {
                        Id = id,
                        Question = request.Question,
                        Answer = request.Answer
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Questions)
            .Produces<QuestionDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName(ModuleName);
    }
}
