using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class AddSectionToQuizRequest
{
    public required string Title { get; init; }
    public required string Description { get; init; }
}

public sealed class AddSectionToQuizEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/quizzes/{quizId:guid}/sections", async (
                Guid quizId,
                AddSectionToQuizRequest request,
                ICommandHandler<AddSectionToQuizCommand, SectionDto> handler) =>
            {
                var command = new AddSectionToQuizCommand
                {
                    QuizId = quizId,
                    Title = request.Title,
                    Description = request.Description
                };

                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<SectionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("AddSectionToQuiz");
    }
}
