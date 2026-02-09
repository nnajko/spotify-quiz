using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Credits.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminGetUserCreditsEndpoint : ICarterModule
{
    public const string ModuleName = "AdminGetUserCredits";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/admin/users/{userId:guid}/credits", async (
                Guid userId,
                IQueryHandler<AdminGetUserCreditsQuery, UserCreditsResponse> queryHandler) =>
            {
                var query = new AdminGetUserCreditsQuery
                {
                    UserId = userId
                };

                var result = await queryHandler.Handle(query).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Admin)
            .Produces<UserCreditsResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}
