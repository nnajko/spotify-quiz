using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Questions.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Questions;

public sealed class RegenerateQuestionEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/questions/{id:guid}/regenerate", async (
                Guid id,
                ICommandHandler<RegenerateQuestionCommand, QuestionDto> handler) =>
            {
                var command = new RegenerateQuestionCommand { Id = id };
                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Questions)
            .Produces<QuestionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("RegenerateQuestion");
    }
}
