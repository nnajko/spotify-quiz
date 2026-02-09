using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Questions.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Questions;

public sealed class CreateQuestionRequest
{
    public required Guid SongId { get; init; }
    public required string Question { get; init; }
    public required string Answer { get; init; }
}

public sealed class CreateQuestionEndpoint : ICarterModule
{
    public const string ModuleName = "CreateQuestion";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/questions", async (
                CreateQuestionRequest request,
                ICommandHandler<CreateQuestionCommand, QuestionDto> commandHandler) =>
            {
                var command = new CreateQuestionCommand
                {
                    SongId = request.SongId,
                    Question = request.Question,
                    Answer = request.Answer
                };

                var result = await commandHandler.Handle(command, CancellationToken.None).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Questions)
            .Produces<QuestionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}