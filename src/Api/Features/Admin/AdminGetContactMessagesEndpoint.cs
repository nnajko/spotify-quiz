using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Contact.Queries;

using Carter;

using SharedKernel;
using SharedKernel.Errors;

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
                    string? status,
                    string? search,
                    IQueryHandler<GetContactMessagesQuery, ContactMessagesResponse> queryHandler,
                    CancellationToken cancellationToken) =>
                {
                    bool? unread;
                    if (string.IsNullOrEmpty(status) || string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
                    {
                        unread = null;
                    }
                    else if (string.Equals(status, "unread", StringComparison.OrdinalIgnoreCase))
                    {
                        unread = true;
                    }
                    else if (string.Equals(status, "read", StringComparison.OrdinalIgnoreCase))
                    {
                        unread = false;
                    }
                    else
                    {
                        return Results.BadRequest(ContactErrors.InvalidStatus);
                    }

                    var query = new GetContactMessagesQuery
                    {
                        Page = page ?? 1,
                        PageSize = pageSize ?? 20,
                        Unread = unread,
                        Search = search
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