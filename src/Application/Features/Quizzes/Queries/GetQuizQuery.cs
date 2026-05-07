using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Queries;

public sealed record GetQuizQuery : IQuery<QuizDto>
{
    public required Guid Id { get; init; }
}

internal sealed class GetQuizQueryHandler(
    IApplicationDbContext context,
    ICacheService cacheService,
    IQuizSettings quizSettings
) : IQueryHandler<GetQuizQuery, QuizDto>
{
    private static readonly TimeSpan PublicQuizCacheDuration = TimeSpan.FromMinutes(15);

    public async Task<Result<QuizDto>> Handle(GetQuizQuery query, CancellationToken cancellationToken = default)
    {
        // Try to get from cache first (only for public quizzes)
        var cacheKey = CacheKeys.Quiz(query.Id);
        var cachedResult = cacheService.GetValue<QuizDto>(cacheKey);
        if (cachedResult is not null)
        {
            return cachedResult;
        }

        var quiz = await context.Quizzes
            .AsNoTracking()
            .Include(x => x.Sections)
            .ThenInclude(x => x.Questions)
            .Include(x => x.Tags)
            .Where(x => x.Id == query.Id)
            .FirstOrDefaultAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<QuizDto>(QuizErrors.NotFound);
        }

        // Aggregate ratings separately so we don't pull every QuizRating row.
        const int MinRatingsForAverage = 3;
        var ratingCount = await context.QuizRatings
            .CountAsync(r => r.QuizId == quiz.Id, cancellationToken)
            .ConfigureAwait(false);
        double? ratingAverage = null;
        if (ratingCount >= MinRatingsForAverage)
        {
            ratingAverage = await context.QuizRatings
                .Where(r => r.QuizId == quiz.Id)
                .AverageAsync(r => (double)r.Stars, cancellationToken)
                .ConfigureAwait(false);
        }

        var favoriteCount = await context.QuizFavorites
            .CountAsync(f => f.QuizId == quiz.Id, cancellationToken)
            .ConfigureAwait(false);

        // Get all song IDs from the quiz questions
        var songIds = quiz.Sections
            .SelectMany(s => s.Questions)
            .Select(q => q.SongId)
            .Distinct()
            .ToList();

        // Fetch all songs in a single query
        var songs = await context.Songs
            .AsNoTracking()
            .Where(s => songIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // Map to DTOs with song data
        var quizDto = new QuizDto
        {
            Id = quiz.Id,
            Title = quiz.Title,
            Description = quiz.Description,
            DecisiveQuestion = quiz.DecisiveQuestion,
            DecisiveAnswer = quiz.DecisiveAnswer,
            IsPublic = quiz.IsPublic,
            PublicationStatus = quiz.PublicationStatus.ToString(),
            RejectionReason = quiz.RejectionReason,
            OwnerId = quiz.OwnerId,
            CoverImageUrl = quiz.CoverImageUrl,
            CoverImageThumbUrl = quiz.CoverImageThumbUrl,
            CoverImageAuthor = quiz.CoverImageAuthor,
            CoverImageAuthorUrl = quiz.CoverImageAuthorUrl,
            RegenerationsUsed = quiz.RegenerationsUsed,
            RegenerationCap = quizSettings.RegenerationCap,
            Tags = quiz.Tags
                .OrderBy(t => t.Name)
                .Select(t => new TagDto { Id = t.Id, Slug = t.Slug, Name = t.Name, IsActive = t.IsActive })
                .ToList(),
            RatingAverage = ratingAverage,
            RatingCount = ratingCount,
            FavoriteCount = favoriteCount,
            Sections = quiz.Sections
                .OrderBy(s => s.Order)
                .ThenBy(s => s.Created)
                .Select(s => new SectionDto
                {
                    Id = s.Id,
                    Title = s.Title,
                    Description = s.Description,
                    Questions = s.Questions
                        .OrderBy(q => q.Order)
                        .ThenBy(q => q.Created)
                        .Select(q => new QuestionDto
                        {
                            Id = q.Id,
                            SongId = q.SongId,
                            Question = q.SongQuestion,
                            Answer = q.SongAnswer,
                            Song = songs.TryGetValue(q.SongId, out var song)
                                ? new SongDto
                                {
                                    Id = song.Id,
                                    Identifier = song.Identifier,
                                    Title = song.Title,
                                    Artist = song.Artist,
                                    Album = song.Album,
                                    Year = song.Year,
                                    PreviewUrl = song.PreviewUrl
                                }
                                : null
                        }).ToList()
                }).ToList()
        };

        // Cache only approved (public) quizzes
        if (quiz.PublicationStatus == PublicationStatus.Approved)
        {
            cacheService.SetValue(cacheKey, quizDto, PublicQuizCacheDuration);
        }

        return quizDto;
    }
}