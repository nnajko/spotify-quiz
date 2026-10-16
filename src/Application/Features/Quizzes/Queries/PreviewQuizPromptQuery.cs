using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Common;
using Domain.Entities;
using Domain.Enums;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Queries;

/// <summary>The assembled generation prompt for a style, theme and guidance. Admin only; no AI call.</summary>
public sealed record PreviewQuizPromptQuery : IQuery<QuizPromptPreviewDto>
{
    public QuizStyle Style { get; init; } = QuizStyle.Classic;
    public string? Theme { get; init; }
    public string? PromptGuidance { get; init; }

    /// <summary>Set for a trivia quiz: previews the trivia prompt for this topic.</summary>
    public string? Topic { get; init; }
}

public sealed record QuizPromptPreviewDto
{
    public required string Prompt { get; init; }
}

internal sealed class PreviewQuizPromptQueryHandler(
    IQuizPromptPreview preview,
    ICurrentUser currentUser
) : IQueryHandler<PreviewQuizPromptQuery, QuizPromptPreviewDto>
{
    public Task<Result<QuizPromptPreviewDto>> Handle(PreviewQuizPromptQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Task.FromResult(Result.Failure<QuizPromptPreviewDto>(UserErrors.NotAuthorized));
        }

        if (!Enum.IsDefined(query.Style))
        {
            return Task.FromResult(Result.Failure<QuizPromptPreviewDto>(QuizErrors.InvalidStyle));
        }

        if (!string.IsNullOrWhiteSpace(query.Theme) && !SeasonCatalog.IsKnown(query.Theme))
        {
            return Task.FromResult(Result.Failure<QuizPromptPreviewDto>(SeasonErrors.NotFound));
        }

        if (query.PromptGuidance?.Trim().Length > Quiz.GenerationGuidanceMaxLength)
        {
            return Task.FromResult(Result.Failure<QuizPromptPreviewDto>(QuizErrors.GuidanceTooLong));
        }

        var extras = new QuizPromptExtras(SeasonCatalog.Find(query.Theme)?.Slug, query.PromptGuidance);
        return Task.FromResult(Result.Success(new QuizPromptPreviewDto
        {
            Prompt = string.IsNullOrWhiteSpace(query.Topic)
                ? preview.BuildQuizPrompt(query.Style, extras)
                : preview.BuildTriviaPrompt(query.Topic.Trim(), query.Style, extras)
        }));
    }
}
