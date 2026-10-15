using System.Diagnostics.CodeAnalysis;

using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Queries;

public record AdminUserListItemDto
{
    public required Guid Id { get; init; }
    public required string Email { get; init; }
    public required string DisplayName { get; init; }
    public string? Username { get; init; }
    public required UserRole Role { get; init; }
    public required bool EmailVerified { get; init; }
    public required DateTimeOffset CreatedOnUtc { get; init; }
    public DateTimeOffset? LastSeenOnUtc { get; init; }
    public required int QuizCount { get; init; }

    /// <summary>Unused, unexpired credits.</summary>
    public required int CreditBalance { get; init; }

    /// <summary>How the user signs in: "email", "google" or "both".</summary>
    public required string AuthProvider { get; init; }
}

public sealed record AdminUsersResponse
{
    public required IReadOnlyList<AdminUserListItemDto> Items { get; init; }
    public required int TotalCount { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
}

/// <summary>Server-side paged, searchable and sortable user list for the admin panel.</summary>
public sealed record AdminGetUsersQuery : IQuery<AdminUsersResponse>
{
    public static readonly IReadOnlyList<string> SortKeys = ["createdOnUtc", "lastSeenOnUtc", "email", "displayName", "quizCount"];

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
    public string? Search { get; init; }
    public UserRole? Role { get; init; }
    public bool? Verified { get; init; }
    public string Sort { get; init; } = "createdOnUtc";
    public bool Descending { get; init; } = true;
}

internal sealed class AdminGetUsersQueryHandler(
    IApplicationDbContext context,
    TimeProvider timeProvider
) : IQueryHandler<AdminGetUsersQuery, AdminUsersResponse>
{
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Search terms are lower-cased to match the SQL lower() comparison")]
    public async Task<Result<AdminUsersResponse>> Handle(AdminGetUsersQuery query, CancellationToken cancellationToken = default)
    {
        if (!AdminGetUsersQuery.SortKeys.Contains(query.Sort))
        {
            return Result.Failure<AdminUsersResponse>(UserErrors.InvalidSort);
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var users = context.Users.AsNoTracking();

        if (query.Role is { } role)
        {
            users = users.Where(u => u.Role == role);
        }

        if (query.Verified is { } verified)
        {
            users = verified
                ? users.Where(u => u.EmailVerifiedOnUtc != null)
                : users.Where(u => u.EmailVerifiedOnUtc == null);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            foreach (var term in query.Search.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var pattern = $"%{term}%";
                // ToLower(), not ToLowerInvariant(): Npgsql can't translate the invariant variant
#pragma warning disable CA1304, CA1311 // EF translates ToLower() to SQL lower()
                users = users.Where(u =>
                    EF.Functions.Like(u.Email.ToLower(), pattern) ||
                    EF.Functions.Like(u.FirstName.ToLower(), pattern) ||
                    EF.Functions.Like(u.LastName.ToLower(), pattern) ||
                    (u.Username != null && EF.Functions.Like(u.Username.ToLower(), pattern)));
#pragma warning restore CA1304, CA1311
            }
        }

        var totalCount = await users.CountAsync(cancellationToken).ConfigureAwait(false);

        var now = timeProvider.GetUtcNow();
        var rows = users.Select(u => new
        {
            User = u,
            QuizCount = context.Quizzes.Count(q => q.OwnerId == u.Id),
            CreditBalance = context.Credits.Count(c => c.UserId == u.Id && !c.IsUsed && c.ExpiresAt > now)
        });

        rows = (query.Sort, query.Descending) switch
        {
            ("email", false) => rows.OrderBy(r => r.User.Email),
            ("email", true) => rows.OrderByDescending(r => r.User.Email),
            ("displayName", false) => rows.OrderBy(r => r.User.FirstName).ThenBy(r => r.User.LastName),
            ("displayName", true) => rows.OrderByDescending(r => r.User.FirstName).ThenByDescending(r => r.User.LastName),
            ("lastSeenOnUtc", false) => rows.OrderBy(r => r.User.LastSeenAt == null).ThenBy(r => r.User.LastSeenAt),
            ("lastSeenOnUtc", true) => rows.OrderBy(r => r.User.LastSeenAt == null).ThenByDescending(r => r.User.LastSeenAt),
            ("quizCount", false) => rows.OrderBy(r => r.QuizCount),
            ("quizCount", true) => rows.OrderByDescending(r => r.QuizCount),
            (_, false) => rows.OrderBy(r => r.User.CreatedOnUtc),
            _ => rows.OrderByDescending(r => r.User.CreatedOnUtc)
        };

        var items = await rows
            .Select(r => new AdminUserListItemDto
            {
                Id = r.User.Id,
                Email = r.User.Email,
                DisplayName = (r.User.FirstName + " " + r.User.LastName).Trim(),
                Username = r.User.Username,
                Role = r.User.Role,
                EmailVerified = r.User.EmailVerifiedOnUtc != null,
                CreatedOnUtc = r.User.CreatedOnUtc,
                LastSeenOnUtc = r.User.LastSeenAt,
                QuizCount = r.QuizCount,
                CreditBalance = r.CreditBalance,
                AuthProvider = r.User.GoogleSubject == null
                    ? "email"
                    : r.User.PasswordHash == User.UnusablePasswordHash ? "google" : "both"
            })
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new AdminUsersResponse
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }
}
