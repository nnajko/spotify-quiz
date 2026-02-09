using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Credits.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Credits;

public sealed class GetUserCreditsEndpoint : ICarterModule
{
    public const string ModuleName = "GetUserCredits";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/credits", async (
                IQueryHandler<GetUserCreditsQuery, UserCreditsResponse> queryHandler) =>
            {
                var query = new GetUserCreditsQuery();
                var result = await queryHandler.Handle(query).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Credits)
            .Produces<UserCreditsResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}
