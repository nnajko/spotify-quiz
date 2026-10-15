using Api.Common;
using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Users.Queries;

using Carter;

using Domain.Enums;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.Admin;

/// <summary>Paged user list and user detail for the admin panel.</summary>
public sealed class AdminUsersEndpoint : ICarterModule
{
    private static readonly ApplicationError InvalidRole = new("User.InvalidRole", "Unknown role.");

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/users")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        group.MapGet("", async (
                int? page,
                int? pageSize,
                string? search,
                string? role,
                bool? verified,
                string? sort,
                string? dir,
                IQueryHandler<AdminGetUsersQuery, AdminUsersResponse> handler,
                CancellationToken cancellationToken) =>
            {
                UserRole? roleFilter = null;
                if (!string.IsNullOrEmpty(role))
                {
                    if (!Enum.TryParse<UserRole>(role, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
                    {
                        return Results.BadRequest(InvalidRole);
                    }

                    roleFilter = parsed;
                }

                if (!SortDirection.TryParse(dir, out var descending))
                {
                    return Results.BadRequest(SortDirection.InvalidDirection);
                }

                var result = await handler.Handle(new AdminGetUsersQuery
                {
                    Page = page ?? 1,
                    PageSize = pageSize ?? 25,
                    Search = search,
                    Role = roleFilter,
                    Verified = verified,
                    Sort = string.IsNullOrEmpty(sort) ? "createdOnUtc" : sort,
                    Descending = descending
                }, cancellationToken).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<AdminUsersResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminGetUsers");

        group.MapGet("{id:guid}", async (
                Guid id,
                IQueryHandler<AdminGetUserDetailQuery, AdminUserDetailDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler
                    .Handle(new AdminGetUserDetailQuery(id), cancellationToken)
                    .ConfigureAwait(false);

                if (result.IsSuccess)
                {
                    return Results.Ok(result.Value);
                }

                return result.ApplicationError.Code == UserErrors.NotFound.Code
                    ? Results.NotFound(result.ApplicationError)
                    : Results.BadRequest(result.ApplicationError);
            })
            .Produces<AdminUserDetailDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName("AdminGetUserDetail");
    }
}
