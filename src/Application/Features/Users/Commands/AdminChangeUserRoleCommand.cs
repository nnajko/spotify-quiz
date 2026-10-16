using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

/// <summary>
/// Response DTO for admin change user role operation.
/// </summary>
public sealed record AdminChangeUserRoleResponse
{
    public required Guid UserId { get; init; }
    public required string Email { get; init; }
    public required UserRole PreviousRole { get; init; }
    public required UserRole NewRole { get; init; }
}

/// <summary>
/// Admin-only command to change a user's role.
/// </summary>
public sealed record AdminChangeUserRoleCommand : ICommand<AdminChangeUserRoleResponse>
{
    public required Guid UserId { get; init; }
    public required UserRole NewRole { get; init; }
}

internal sealed class AdminChangeUserRoleCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<AdminChangeUserRoleCommand, AdminChangeUserRoleResponse>
{
    public async Task<Result<AdminChangeUserRoleResponse>> Handle(
        AdminChangeUserRoleCommand command,
        CancellationToken cancellationToken = default)
    {
        // Only admins can change roles
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<AdminChangeUserRoleResponse>(UserErrors.NotAuthorized);
        }

        // Prevent admin from changing their own role (safety measure)
        if (currentUser.UserId == command.UserId)
        {
            return Result.Failure<AdminChangeUserRoleResponse>(
                new ApplicationError("CannotChangeOwnRole", "You cannot change your own role"));
        }

        // Find the target user
        var user = await context.Users
            .FirstOrDefaultAsync(u => u.Id == command.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return Result.Failure<AdminChangeUserRoleResponse>(UserErrors.NotFound);
        }

        var previousRole = user.Role;

        // No change needed
        if (previousRole == command.NewRole)
        {
            return new AdminChangeUserRoleResponse
            {
                UserId = user.Id,
                Email = user.Email,
                PreviousRole = previousRole,
                NewRole = command.NewRole
            };
        }

        // Update the role using EF Core's SetValues (works with init-only properties)
        var entry = context.Users.Entry(user);
        entry.CurrentValues.SetValues(new { Role = command.NewRole });

        // Revoke sessions so the new role takes effect at the next login rather than lingering
        // for the lifetime of the user's refresh token
        var refreshTokens = await context.RefreshTokens
            .Where(x => x.UserId == user.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        context.RefreshTokens.RemoveRange(refreshTokens);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Admin-owned quizzes are publicly credited to Quizlas, so becoming or leaving admin
        // changes the creator shown on the user's quiz pages, list cards and profile.
        List<Guid> publicQuizIds = await UserPublicContent
            .LoadPublicQuizIdsAsync(context, user.Id, cancellationToken)
            .ConfigureAwait(false);
        cacheInvalidation.InvalidateUserPublicContent(publicQuizIds, user.Username);

        return new AdminChangeUserRoleResponse
        {
            UserId = user.Id,
            Email = user.Email,
            PreviousRole = previousRole,
            NewRole = command.NewRole
        };
    }
}