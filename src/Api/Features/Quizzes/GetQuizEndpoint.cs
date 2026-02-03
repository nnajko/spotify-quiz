using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Quizzes.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class GetQuizEndpoint : ICarterModule
{
    public const string ModuleName = "GetQuiz";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/quizzes/{id}", async (
                Guid id,
                IQueryHandler<GetQuizQuery, QuizDto> queryHandler) =>
            {
                var query = new GetQuizQuery { Id = id };

                var result = await queryHandler.Handle(query, CancellationToken.None).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}