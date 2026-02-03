using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Quizzes.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class GetQuizzesEndpoint : ICarterModule
{
    public const string ModuleName = "GetQuizzes";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/quizzes",
                async (IQueryHandler<GetQuizzesQuery, IReadOnlyList<QuizDto>> queryHandler) =>
                {
                    var query = new GetQuizzesQuery();

                    var result = await queryHandler.Handle(query).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Quizzes)
            .Produces<IReadOnlyList<QuizDto>>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}