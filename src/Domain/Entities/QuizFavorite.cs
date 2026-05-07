using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// A user's bookmark/favorite on a public quiz. Idempotent — at most one row per (quiz, user).
/// </summary>
public class QuizFavorite : BaseAuditableEntity
{
    public required Guid QuizId { get; init; }

    public Quiz? Quiz { get; init; }

    public required Guid UserId { get; init; }

    public User? User { get; init; }
}
