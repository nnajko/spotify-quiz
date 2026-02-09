using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Users.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class GetUsersEndpoint : ICarterModule
{
    public const string ModuleName = "GetUsers";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/users",
                async (IQueryHandler<GetUsersQuery, IReadOnlyList<UserDto>> queryHandler) =>
                {
                    var query = new GetUsersQuery();

                    var result = await queryHandler.Handle(query).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Users)
            .Produces<IReadOnlyList<UserDto>>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}