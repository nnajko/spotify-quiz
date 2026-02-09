using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Questions.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Questions;

public sealed class GetQuestionEndpoint : ICarterModule
{
    public const string ModuleName = "GetQuestion";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/questions/{id}",
                async (
                    Guid id,
                    IQueryHandler<GetQuestionQuery, QuestionDto> queryHandler
                ) =>
                {
                    var query = new GetQuestionQuery { Id = id };

                    var result = await queryHandler.Handle(query).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Questions)
            .Produces<QuestionDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}