using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Users.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class GetPublicProfileEndpoint : ICarterModule
{
    public const string ModuleName = "GetPublicProfile";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/users/{username}/profile", async (
                string username,
                IQueryHandler<GetPublicProfileQuery, PublicProfileDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetPublicProfileQuery { Username = username }, cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Users)
            .Produces<PublicProfileDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .AllowAnonymous()
            .WithName(ModuleName);
    }
}
