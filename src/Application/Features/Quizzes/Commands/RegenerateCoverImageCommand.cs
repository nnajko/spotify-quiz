using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

/// <summary>
/// DTO returned after regenerating a quiz cover image.
/// </summary>
public sealed record CoverImageDto
{
    public required Guid QuizId { get; init; }
    public string? CoverImageUrl { get; init; }
    public string? CoverImageThumbUrl { get; init; }
    public string? CoverImageAuthor { get; init; }
    public string? CoverImageAuthorUrl { get; init; }
}

/// <summary>
/// Command to regenerate the Unsplash cover image for a quiz. Admin only.
/// </summary>
public sealed record RegenerateCoverImageCommand : ICommand<CoverImageDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class RegenerateCoverImageCommandHandler(
    IApplicationDbContext context,
    IImageSearchService imageSearchService,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<RegenerateCoverImageCommand, CoverImageDto>
{
    public async Task<Result<CoverImageDto>> Handle(
        RegenerateCoverImageCommand command,
        CancellationToken cancellationToken = default)
    {
        var quiz = await context.Quizzes
            .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<CoverImageDto>(QuizErrors.NotFound);
        }

        // Use AI-generated keywords if available, fall back to quiz title
        var imageQuery = !string.IsNullOrWhiteSpace(quiz.CoverImageSearchKeywords)
            ? quiz.CoverImageSearchKeywords
            : quiz.Title;

        var coverImageResult = await imageSearchService
            .SearchCoverImageAsync(imageQuery, cancellationToken)
            .ConfigureAwait(false);

        if (coverImageResult is not null)
        {
            quiz.CoverImageUrl = coverImageResult.Url;
            quiz.CoverImageThumbUrl = coverImageResult.ThumbUrl;
            quiz.CoverImageAuthor = coverImageResult.Author;
            quiz.CoverImageAuthorUrl = coverImageResult.AuthorUrl;
        }
        else
        {
            quiz.CoverImageUrl = null;
            quiz.CoverImageThumbUrl = null;
            quiz.CoverImageAuthor = null;
            quiz.CoverImageAuthorUrl = null;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (quiz.IsPublic)
        {
            cacheInvalidation.InvalidateQuiz(quiz.Id);
        }

        return new CoverImageDto
        {
            QuizId = quiz.Id,
            CoverImageUrl = quiz.CoverImageUrl,
            CoverImageThumbUrl = quiz.CoverImageThumbUrl,
            CoverImageAuthor = quiz.CoverImageAuthor,
            CoverImageAuthorUrl = quiz.CoverImageAuthorUrl
        };
    }
}
