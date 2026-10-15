using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record UpdateUserCommand : ICommand<UserDto>
{
    public required Guid Id { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public string? LanguagePreference { get; init; }
}

internal sealed class UpdateUserCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<UpdateUserCommand, UserDto>
{
    public async Task<Result<UserDto>> Handle(UpdateUserCommand command, CancellationToken cancellationToken = default)
    {
        var user = await context.Users
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (user == null)
        {
            return Result.Failure<UserDto>(UserErrors.NotFound);
        }

        // Check authorization: user can only update themselves, or admin can update anyone
        if (!currentUser.IsAdmin && currentUser.UserId != command.Id)
        {
            return Result.Failure<UserDto>(UserErrors.NotAuthorized);
        }

        // Update user properties using reflection to work around init-only setters
        // In a real scenario, you might want to make these properties settable or use a different approach
        bool nameChanged = user.FirstName != command.FirstName || user.LastName != command.LastName;
        var entry = context.Users.Entry(user);
        entry.CurrentValues.SetValues(new { FirstName = command.FirstName, LastName = command.LastName });

        // Update language preference if provided
        if (command.LanguagePreference is not null)
        {
            user.LanguagePreference = command.LanguagePreference;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (nameChanged)
        {
            // The profile and the user's quiz pages show the creator's name.
            List<Guid> publicQuizIds = await UserPublicContent
                .LoadPublicQuizIdsAsync(context, user.Id, cancellationToken)
                .ConfigureAwait(false);
            cacheInvalidation.InvalidateUserPublicContent(publicQuizIds, user.Username);
        }

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email,
            FirstName = command.FirstName,
            LastName = command.LastName,
            Role = user.Role,
            LanguagePreference = user.LanguagePreference
        };
    }
}