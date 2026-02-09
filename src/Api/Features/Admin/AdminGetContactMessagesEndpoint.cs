using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Contact.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminGetContactMessagesEndpoint : ICarterModule
{
    public const string ModuleName = "AdminGetContactMessages";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/admin/contact-messages",
                async (
                    int? page,
                    int? pageSize,
                    IQueryHandler<GetContactMessagesQuery, ContactMessagesResponse> queryHandler,
                    CancellationToken cancellationToken) =>
                {
                    var query = new GetContactMessagesQuery
                    {
                        Page = page ?? 1,
                        PageSize = pageSize ?? 20
                    };

                    var result = await queryHandler.Handle(query, cancellationToken).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Admin)
            .Produces<ContactMessagesResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}
