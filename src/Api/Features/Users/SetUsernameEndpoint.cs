using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Users.Commands;
using Application.Features.Users.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class SetUsernameRequest
{
    public string? Username { get; init; }
}

public sealed class SetUsernameEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPut("api/users/me/username", async (
                SetUsernameRequest request,
                ICommandHandler<SetUsernameCommand, UsernameDto> handler) =>
            {
                var command = new SetUsernameCommand { Username = request.Username };
                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Users)
            .Produces<UsernameDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("SetUsername");

        app.MapGet("api/users/me/username", async (
                IQueryHandler<GetMyUsernameQuery, UsernameDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetMyUsernameQuery(), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Users)
            .Produces<UsernameDto>()
            .RequireAuthorization()
            .WithName("GetMyUsername");
    }
}
