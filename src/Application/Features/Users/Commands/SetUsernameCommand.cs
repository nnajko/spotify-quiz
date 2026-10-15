using System.Text.RegularExpressions;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record SetUsernameCommand : ICommand<UsernameDto>
{
    /// <summary>The username to claim. Pass null/empty to clear the existing username.</summary>
    public required string? Username { get; init; }
}

internal sealed partial class SetUsernameCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<SetUsernameCommand, UsernameDto>
{
    [GeneratedRegex(@"^[a-z0-9-]{3,30}$")]
    private static partial Regex UsernameRegex();

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Lowercase normalization for slug/username canonicalization")]
    public async Task<Result<UsernameDto>> Handle(SetUsernameCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<UsernameDto>(UserErrors.Unauthorized);
        }

        var trimmed = command.Username?.Trim().ToLowerInvariant();
        var normalized = string.IsNullOrEmpty(trimmed) ? null : trimmed;

        if (normalized is not null && !UsernameRegex().IsMatch(normalized))
        {
            return Result.Failure<UsernameDto>(UserErrors.InvalidUsername);
        }

        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure<UsernameDto>(UserErrors.NotFound);
        }

        if (normalized is not null && normalized != user.Username)
        {
            var taken = await context.Users
                .AnyAsync(u => u.Username == normalized && u.Id != userId, cancellationToken)
                .ConfigureAwait(false);
            if (taken)
            {
                return Result.Failure<UsernameDto>(UserErrors.UsernameTaken);
            }
        }

        string? previous = user.Username;
        user.Username = normalized;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (previous != normalized)
        {
            // Both profile URLs change, and the user's quiz pages link to the profile.
            List<Guid> publicQuizIds = await UserPublicContent
                .LoadPublicQuizIdsAsync(context, userId, cancellationToken)
                .ConfigureAwait(false);
            cacheInvalidation.InvalidateUserPublicContent(publicQuizIds, previous, normalized);
        }

        return new UsernameDto { Username = normalized };
    }
}
