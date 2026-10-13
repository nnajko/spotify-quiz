using System.Text.Json;

using Domain.Entities;

namespace Application.Features.Moderation;

internal static class ModerationReviewMapper
{
    public static QuizModerationReviewDto ToDto(QuizModerationReview review) =>
        new()
        {
            Id = review.Id,
            QuizId = review.QuizId,
            CreatedAt = review.Created,
            Mode = review.Mode.ToString(),
            DeterministicChecksPassed = review.DeterministicChecksPassed,
            DeterministicIssues = ReadList<string>(review.DeterministicIssuesJson),
            WordListHits = ReadList<ModerationWordListHitDto>(review.WordListHitsJson),
            AiDecision = review.AiDecision?.ToString(),
            AiConfidence = review.AiConfidence,
            AiCategories = ReadList<string>(review.AiCategoriesJson),
            AiOffendingFields = ReadList<string>(review.AiOffendingFieldsJson),
            AiReasonForAdmin = review.AiReasonForAdmin,
            AiFeedbackForUser = review.AiFeedbackForUser,
            AiError = review.AiError,
            ModelName = review.ModelName,
            DurationMs = review.DurationMs,
            FinalDecision = review.FinalDecision.ToString(),
            AppliedAction = review.AppliedAction.ToString()
        };

    public static IReadOnlyList<T> ReadList<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<T>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
