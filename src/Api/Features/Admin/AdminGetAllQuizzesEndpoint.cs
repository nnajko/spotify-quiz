using Api.Common;
using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Queries;

using Carter;

using Domain.Enums;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminGetAllQuizzesEndpoint : ICarterModule
{
    public const string ModuleName = "AdminGetAllQuizzes";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/admin/quizzes",
                async (
                    int page,
                    int pageSize,
                    string? search,
                    PublicationStatus? status,
                    string? sort,
                    string? dir,
                    IQueryHandler<GetAllQuizzesQuery, AllQuizzesResponse> queryHandler,
                    CancellationToken cancellationToken) =>
                {
                    if (!SortDirection.TryParse(dir, out var descending))
                    {
                        return Results.BadRequest(SortDirection.InvalidDirection);
                    }

                    var query = new GetAllQuizzesQuery(page, pageSize, search, status, sort ?? "createdOnUtc", descending);

                    var result = await queryHandler
                        .Handle(query, cancellationToken)
                        .ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Admin)
            .Produces<AllQuizzesResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}