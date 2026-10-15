using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Queries;

public sealed record AdminUserQuizDto
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required PublicationStatus PublicationStatus { get; init; }
    public required DateTimeOffset CreatedOnUtc { get; init; }
}

public sealed record AdminCreditTransactionDto
{
    public required Guid Id { get; init; }
    public required CreditTransactionType Type { get; init; }
    public required int Amount { get; init; }
    public required int BalanceAfter { get; init; }
    public required DateTimeOffset Timestamp { get; init; }
    public required string Description { get; init; }
    public Guid? QuizId { get; init; }
}

/// <summary>The user list row plus the latest quizzes and credit history.</summary>
public sealed record AdminUserDetailDto : AdminUserListItemDto
{
    public required IReadOnlyList<AdminUserQuizDto> Quizzes { get; init; }
    public required IReadOnlyList<AdminCreditTransactionDto> CreditTransactions { get; init; }
}

/// <summary>One user for the admin user sheet: the list row plus latest quizzes and credit history.</summary>
public sealed record AdminGetUserDetailQuery(Guid UserId) : IQuery<AdminUserDetailDto>;

internal sealed class AdminGetUserDetailQueryHandler(
    IApplicationDbContext context,
    TimeProvider timeProvider
) : IQueryHandler<AdminGetUserDetailQuery, AdminUserDetailDto>
{
    private const int LatestCount = 20;

    public async Task<Result<AdminUserDetailDto>> Handle(AdminGetUserDetailQuery query, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var user = await context.Users.AsNoTracking()
            .Where(u => u.Id == query.UserId)
            .Select(u => new AdminUserDetailDto
            {
                Id = u.Id,
                Email = u.Email,
                DisplayName = (u.FirstName + " " + u.LastName).Trim(),
                Username = u.Username,
                Role = u.Role,
                EmailVerified = u.EmailVerifiedOnUtc != null,
                CreatedOnUtc = u.CreatedOnUtc,
                LastSeenOnUtc = u.LastSeenAt,
                QuizCount = context.Quizzes.Count(q => q.OwnerId == u.Id),
                CreditBalance = context.Credits.Count(c => c.UserId == u.Id && !c.IsUsed && c.ExpiresAt > now),
                AuthProvider = u.GoogleSubject == null
                    ? "email"
                    : u.PasswordHash == User.UnusablePasswordHash ? "google" : "both",
                Quizzes = Array.Empty<AdminUserQuizDto>(),
                CreditTransactions = Array.Empty<AdminCreditTransactionDto>()
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return Result.Failure<AdminUserDetailDto>(UserErrors.NotFound);
        }

        var quizzes = await context.Quizzes.AsNoTracking()
            .Where(q => q.OwnerId == query.UserId)
            .OrderByDescending(q => q.Created)
            .Take(LatestCount)
            .Select(q => new AdminUserQuizDto
            {
                Id = q.Id,
                Title = q.Title,
                PublicationStatus = q.PublicationStatus,
                CreatedOnUtc = q.Created
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var transactions = await context.CreditTransactions.AsNoTracking()
            .Where(t => t.UserId == query.UserId)
            .OrderByDescending(t => t.Timestamp)
            .Take(LatestCount)
            .Select(t => new AdminCreditTransactionDto
            {
                Id = t.Id,
                Type = t.Type,
                Amount = t.Amount,
                BalanceAfter = t.BalanceAfter,
                Timestamp = t.Timestamp,
                Description = t.Description,
                QuizId = t.QuizId
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return user with { Quizzes = quizzes, CreditTransactions = transactions };
    }
}
