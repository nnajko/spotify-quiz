using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Credits.Queries;

/// <summary>
/// Admin-only query to retrieve any user's credit information.
/// </summary>
public sealed record AdminGetUserCreditsQuery : IQuery<UserCreditsResponse>
{
    public required Guid UserId { get; init; }
}

internal sealed class AdminGetUserCreditsQueryHandler(
    ICreditService creditService,
    ICurrentUser currentUser,
    IApplicationDbContext context
) : IQueryHandler<AdminGetUserCreditsQuery, UserCreditsResponse>
{
    private const int RateLimitMinutes = 30;

    public async Task<Result<UserCreditsResponse>> Handle(
        AdminGetUserCreditsQuery request,
        CancellationToken cancellationToken = default)
    {
        // Only admins can view other users' credits
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<UserCreditsResponse>(UserErrors.NotAuthorized);
        }

        // Verify the target user exists
        var userExists = await context.Users
            .AnyAsync(u => u.Id == request.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (!userExists)
        {
            return Result.Failure<UserCreditsResponse>(UserErrors.NotFound);
        }

        // Get detailed credit information
        var credits = await creditService
            .GetAvailableCreditsDetailedAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        var maxSongs = await creditService
            .GetMaxSongsPerQuizAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        // Check if user can generate
        var canGenerateResult = await creditService
            .CanGenerateQuizAsync(request.UserId, RateLimitMinutes, cancellationToken)
            .ConfigureAwait(false);

        // Calculate next allowed generation time
        DateTimeOffset? nextGenerationAllowedAt = null;
        if (!canGenerateResult.IsSuccess && credits.Count > 0)
        {
            var lastGeneration = await creditService
                .GetLastQuizGenerationTimeAsync(request.UserId, cancellationToken)
                .ConfigureAwait(false);

            if (lastGeneration.HasValue)
            {
                nextGenerationAllowedAt = lastGeneration.Value.AddMinutes(RateLimitMinutes);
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
            CanGenerate = canGenerateResult.IsSuccess,
            MaxSongs = maxSongs,
            NextGenerationAllowedAt = nextGenerationAllowedAt
        };

        return response;
    }
}