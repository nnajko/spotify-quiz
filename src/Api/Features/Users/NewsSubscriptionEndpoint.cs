using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Mailings;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

/// <summary>
/// Unsubscribe links in mailings. No sign-in: the signed token identifies the user. POST to
/// <c>unsubscribe</c> is also the RFC 8058 one-click target inboxes call directly.
/// </summary>
public sealed class NewsSubscriptionEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/mailings")
            .WithTags(Tags.Users)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public");

        group.MapGet("unsubscribe", async (string? token, IQueryHandler<GetNewsSubscriptionQuery, NewsSubscriptionDto> handler, CancellationToken ct) =>
            {
                var result = await handler.Handle(new GetNewsSubscriptionQuery(token), ct).ConfigureAwait(false);
                return result.IsFailure ? Results.BadRequest(result.ApplicationError) : Results.Ok(result.Value);
            })
            .Produces<NewsSubscriptionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("GetNewsSubscription");

        group.MapPost("unsubscribe", async (string? token, ICommandHandler<SetNewsSubscriptionCommand, NewsSubscriptionDto> handler, CancellationToken ct) =>
            {
                var result = await handler.Handle(new SetNewsSubscriptionCommand(token, Subscribed: false), ct).ConfigureAwait(false);
                return result.IsFailure ? Results.BadRequest(result.ApplicationError) : Results.Ok(result.Value);
            })
            .Produces<NewsSubscriptionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("UnsubscribeNews");

        group.MapPost("resubscribe", async (string? token, ICommandHandler<SetNewsSubscriptionCommand, NewsSubscriptionDto> handler, CancellationToken ct) =>
            {
                var result = await handler.Handle(new SetNewsSubscriptionCommand(token, Subscribed: true), ct).ConfigureAwait(false);
                return result.IsFailure ? Results.BadRequest(result.ApplicationError) : Results.Ok(result.Value);
            })
            .Produces<NewsSubscriptionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("ResubscribeNews");
    }
}
