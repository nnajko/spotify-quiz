using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// A user's 1–5 star rating on a public quiz. One row per (quiz, user); users can change
/// their rating later (handler upserts).
/// </summary>
public class QuizRating : BaseAuditableEntity
{
    public required Guid QuizId { get; init; }

    public Quiz? Quiz { get; init; }

    public required Guid UserId { get; init; }

    public User? User { get; init; }

    /// <summary>Star value, 1–5. Validated at the command layer.</summary>
    public required int Stars { get; set; }
}
