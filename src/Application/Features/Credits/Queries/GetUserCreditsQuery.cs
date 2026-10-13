using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Credits.Queries;

/// <summary>
/// Information about a single credit.
/// </summary>
public sealed record CreditInfoDto
{
    public required Guid Id { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public required string Source { get; init; }
    public required DateTimeOffset GrantedAt { get; init; }
}

/// <summary>
/// Response containing user's credit information.
/// </summary>
public sealed record UserCreditsResponse
{
    public required int Available { get; init; }
    public required IReadOnlyList<CreditInfoDto> Credits { get; init; }
    public required bool CanGenerate { get; init; }
    public required int MaxSongs { get; init; }
    public DateTimeOffset? NextGenerationAllowedAt { get; init; }
}

/// <summary>
/// Query to retrieve the current user's credit information.
/// </summary>
public sealed record GetUserCreditsQuery : IQuery<UserCreditsResponse>;

internal sealed class GetUserCreditsQueryHandler(
    ICreditService creditService,
    ICurrentUser currentUser
) : IQueryHandler<GetUserCreditsQuery, UserCreditsResponse>
{
    private const int RateLimitMinutes = 30;

    public async Task<Result<UserCreditsResponse>> Handle(
        GetUserCreditsQuery request,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<UserCreditsResponse>(UserErrors.Unauthorized);
        }

        // Get detailed credit information
        var credits = await creditService
            .GetAvailableCreditsDetailedAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        // Admins bypass rate limiting and credit checks
        bool canGenerate;
        DateTimeOffset? nextGenerationAllowedAt = null;
        int maxSongs;

        if (currentUser.IsAdmin)
        {
            canGenerate = true;
            maxSongs = QuizSongLimits.PaidTierMax;
        }
        else
        {
            maxSongs = await creditService
                .GetMaxSongsPerQuizAsync(userId, cancellationToken)
                .ConfigureAwait(false);

            // Check if user can generate (has credits and is not rate limited)
            var canGenerateResult = await creditService
                .CanGenerateQuizAsync(userId, RateLimitMinutes, cancellationToken)
                .ConfigureAwait(false);

            canGenerate = canGenerateResult.IsSuccess;

            // Calculate next allowed generation time
            if (!canGenerate && credits.Count > 0)
            {
                // User has credits but is rate limited
                var lastGeneration = await creditService
                    .GetLastQuizGenerationTimeAsync(userId, cancellationToken)
                    .ConfigureAwait(false);

                if (lastGeneration.HasValue)
                {
                    nextGenerationAllowedAt = lastGeneration.Value.AddMinutes(RateLimitMinutes);
                }
            }
        }

        var response = new UserCreditsResponse
        {
            Available = credits.Count,
            Credits = credits.Select(c => new CreditInfoDto
            {
                Id = c.Id,
                ExpiresAt = c.ExpiresAt,
                Source = c.Source,
                GrantedAt = c.Created
            }).ToList(),
            CanGenerate = canGenerate,
            MaxSongs = maxSongs,
            NextGenerationAllowedAt = nextGenerationAllowedAt
        };

        return response;
    }
}