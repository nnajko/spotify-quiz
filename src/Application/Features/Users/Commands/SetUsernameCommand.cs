using System.Text.RegularExpressions;

using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record SetUsernameCommand : ICommand
{
    /// <summary>The username to claim. Pass null/empty to clear the existing username.</summary>
    public required string? Username { get; init; }
}

internal sealed partial class SetUsernameCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : ICommandHandler<SetUsernameCommand>
{
    [GeneratedRegex(@"^[a-z0-9-]{3,30}$")]
    private static partial Regex UsernameRegex();

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Lowercase normalization for slug/username canonicalization")]
    public async Task<Result> Handle(SetUsernameCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure(UserErrors.Unauthorized);
        }

        var trimmed = command.Username?.Trim().ToLowerInvariant();
        var normalized = string.IsNullOrEmpty(trimmed) ? null : trimmed;

        if (normalized is not null && !UsernameRegex().IsMatch(normalized))
        {
            return Result.Failure(UserErrors.InvalidUsername);
        }

        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure(UserErrors.NotFound);
        }

        if (normalized is not null && normalized != user.Username)
        {
            var taken = await context.Users
                .AnyAsync(u => u.Username == normalized && u.Id != userId, cancellationToken)
                .ConfigureAwait(false);
            if (taken)
            {
                return Result.Failure(UserErrors.UsernameTaken);
            }
        }

        user.Username = normalized;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
