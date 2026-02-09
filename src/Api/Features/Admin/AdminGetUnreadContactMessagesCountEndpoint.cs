using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Contact.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminGetUnreadContactMessagesCountEndpoint : ICarterModule
{
    public const string ModuleName = "AdminGetUnreadContactMessagesCount";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/admin/contact-messages/unread-count",
                async (
                    IQueryHandler<GetUnreadContactMessagesCountQuery, int> queryHandler,
                    CancellationToken cancellationToken) =>
                {
                    var result = await queryHandler
                        .Handle(new GetUnreadContactMessagesCountQuery(), cancellationToken)
                        .ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(new { count = result.Value });
                })
            .WithTags(Tags.Admin)
            .Produces<object>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}
