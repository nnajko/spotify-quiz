using System.Text.RegularExpressions;

using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Application.Features.DailyChallenges;

/// <summary>Identifies who is playing: the logged-in user, or an anonymous browser's player key.</summary>
internal static partial class DailyPlayer
{
    /// <summary>Anonymous player keys are random ids generated in the browser.</summary>
    public static bool IsValidKey(string? key) => key is not null && KeyRegex().IsMatch(key);

    public static Task<DailyChallengeResult?> FindResultAsync(
        IApplicationDbContext context,
        Guid challengeId,
        Guid? userId,
        string? playerKey,
        CancellationToken cancellationToken)
    {
        var query = context.DailyChallengeResults.Where(r => r.DailyChallengeId == challengeId);
        query = userId is { } id
            ? query.Where(r => r.UserId == id)
            : query.Where(r => r.UserId == null && r.PlayerKey == playerKey);
        return query.FirstOrDefaultAsync(cancellationToken);
    }

    [GeneratedRegex("^[A-Za-z0-9-]{8,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyRegex();
}
