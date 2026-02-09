using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Users.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class GetUserEndpoint : ICarterModule
{
    public const string ModuleName = "GetUser";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/users/{id}",
                async (
                    Guid id,
                    IQueryHandler<GetUserQuery, UserDto> queryHandler
                ) =>
                {
                    var query = new GetUserQuery { Id = id };

                    var result = await queryHandler.Handle(query).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Users)
            .Produces<UserDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}