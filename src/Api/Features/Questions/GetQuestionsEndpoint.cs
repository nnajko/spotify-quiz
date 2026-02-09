using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Questions.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Questions;

public sealed class GetQuestionsEndpoint : ICarterModule
{
    public const string ModuleName = "GetQuestions";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/questions", async (
            IQueryHandler<GetQuestionsQuery, IReadOnlyList<QuestionDto>> queryHandler) =>
        {
            var query = new GetQuestionsQuery();

            var result = await queryHandler.Handle(query, CancellationToken.None).ConfigureAwait(false);
            return result.IsFailure
                ? Results.BadRequest(result.ApplicationError)
                : Results.Ok(result.Value);
        })
        .WithTags(Tags.Questions)
        .Produces<IReadOnlyList<QuestionDto>>()
        .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .RequireAuthorization("Admin")
        .WithName(ModuleName);
    }
}