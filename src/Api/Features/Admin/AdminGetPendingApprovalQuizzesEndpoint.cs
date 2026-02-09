using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Queries;

using Carter;

namespace Api.Features.Admin;

public sealed class AdminGetPendingApprovalQuizzesEndpoint : ICarterModule
{
    public const string ModuleName = "AdminGetPendingApprovalQuizzes";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/admin/quizzes/pending-approval",
                async (
                    int page,
                    int pageSize,
                    IQueryHandler<GetPendingApprovalQuizzesQuery, PendingApprovalQuizzesResponse> queryHandler,
                    CancellationToken cancellationToken) =>
                {
                    var query = new GetPendingApprovalQuizzesQuery(page, pageSize);

                    var result = await queryHandler
                        .Handle(query, cancellationToken)
                        .ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Admin)
            .Produces<PendingApprovalQuizzesResponse>()
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}
