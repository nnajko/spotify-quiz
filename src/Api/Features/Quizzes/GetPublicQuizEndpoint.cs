using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Quizzes.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class GetPublicQuizEndpoint : ICarterModule
{
    public const string ModuleName = "GetPublicQuiz";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/quizzes/{id}/public", async (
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
            .AllowAnonymous()
            .WithName(ModuleName);
    }
}
