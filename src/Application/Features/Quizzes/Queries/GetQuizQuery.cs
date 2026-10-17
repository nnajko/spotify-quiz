using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.MultipleChoice;
using Application.Common.Scoring;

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
    IQuizSettings quizSettings,
    ICurrentUser currentUser
) : IQueryHandler<GetQuizQuery, QuizDto>
{
    private static readonly TimeSpan PublicQuizCacheDuration = TimeSpan.FromMinutes(15);

    public async Task<Result<QuizDto>> Handle(GetQuizQuery query, CancellationToken cancellationToken = default)
    {
        // Try to get from cache first (only approved quizzes are cached, so these are visible to everyone)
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
            .Include(x => x.Sections)
            .ThenInclude(x => x.TriviaQuestions)
            .Where(x => x.Id == query.Id)
            .FirstOrDefaultAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<QuizDto>(QuizErrors.NotFound);
        }

        // Drafts, pending and rejected quizzes (including their answers) are only visible to the
        // owner and admins. Report NotFound to everyone else so quiz IDs can't be probed.
        var canView = quiz.PublicationStatus == PublicationStatus.Approved
            || currentUser.IsAdmin
            || (currentUser.UserId is { } userId && quiz.OwnerId == userId);
        if (!canView)
        {
            return Result.Failure<QuizDto>(QuizErrors.NotFound);
        }

        // Read denormalized rating aggregate off the Quiz row; favorite count still needs
        // an aggregate query (favorites aren't denormalized — read frequency is lower).
        const int MinRatingsForAverage = 3;
        var ratingCount = quiz.RatingCount;
        var ratingAverage = quiz.RatingCount >= MinRatingsForAverage ? quiz.RatingAverage : null;

        var favoriteCount = await context.QuizFavorites
            .CountAsync(f => f.QuizId == quiz.Id, cancellationToken)
            .ConfigureAwait(false);

        // Remix lineage: only link to the original while it is public, so a remix never
        // reveals the title of a quiz that has since been unpublished
        var original = quiz.OriginalQuizId is { } originalId
            ? await context.Quizzes
                .AsNoTracking()
                .Where(q => q.Id == originalId && q.PublicationStatus == PublicationStatus.Approved)
                .Select(q => new { q.Id, q.Title })
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false)
            : null;

        // Creator credit: only exposed when the owner has a public profile (a username) and isn't
        // an admin – admin-owned quizzes are credited to Quizlas (see PublicQuizSummaryProjection)
        var ownerInfo = quiz.OwnerId is { } ownerId
            ? await context.Users
                .AsNoTracking()
                .Where(u => u.Id == ownerId)
                .Select(u => new { u.Username, u.FirstName, u.LastName, u.Role })
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false)
            : null;
        var isByQuizlas = ownerInfo is null || !PublicQuizSummaryProjection.ShowsOwnerPublicly(ownerInfo.Role);
        var owner = !isByQuizlas && ownerInfo!.Username is not null ? ownerInfo : null;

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
            Style = quiz.Style.ToString(),
            CanReplaceSongs = quiz.SourcePlaylistIds != null,
            Theme = quiz.Theme,
            GenerationGuidance = currentUser.IsAdmin ? quiz.GenerationGuidance : null,
            Kind = quiz.Kind.ToString(),
            Topic = quiz.Topic,
            IsPartyOnly = quiz.IsPartyOnly,
            RejectionReason = quiz.RejectionReason,
            ModerationFeedback = quiz.ModerationFeedback,
            OwnerId = quiz.OwnerId,
            OwnerUsername = owner?.Username,
            OwnerDisplayName = owner is null ? null : $"{owner.FirstName} {owner.LastName}".Trim(),
            IsByQuizlas = isByQuizlas,
            CreatedAt = quiz.Created,
            UpdatedAt = quiz.LastModified,
            CoverImageUrl = quiz.CoverImageUrl,
            CoverImageThumbUrl = quiz.CoverImageThumbUrl,
            CoverImageAuthor = quiz.CoverImageAuthor,
            CoverImageAuthorUrl = quiz.CoverImageAuthorUrl,
            RegenerationsUsed = quiz.RegenerationsUsed,
            RegenerationCap = quizSettings.RegenerationCap,
            RatingAverage = ratingAverage,
            RatingCount = ratingCount,
            FavoriteCount = favoriteCount,
            OriginalQuizId = original?.Id,
            OriginalQuizTitle = original?.Title,
            RemixCount = quiz.RemixCount,
            Sections = quiz.Sections
                .OrderBy(s => s.Order)
                .ThenBy(s => s.Created)
                .Select(s => new SectionDto
                {
                    Id = s.Id,
                    Title = s.Title,
                    Description = s.Description,
                    // A section holds either trivia questions or song questions, never both.
                    Questions = s.TriviaQuestions.Count > 0
                        ? s.TriviaQuestions
                            .OrderBy(t => t.Order)
                            .ThenBy(t => t.Created)
                            .Select(TriviaQuestionMapping.ToDto)
                            .ToList()
                        : s.Questions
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
                                    YearVerified = YearGuessScoring.EligibleYear(song.Year, song.IsYearReliable, DateTime.UtcNow.Year) is not null,
                                    PreviewUrl = song.PreviewUrl,
                                    Isrc = song.Isrc
                                }
                                : null
                        }).ToList()
                }).ToList()
        };

        // Cache only approved (public) quizzes. The cached copy is shared with everyone, so it
        // never carries the admin-only generation guidance.
        if (quiz.PublicationStatus == PublicationStatus.Approved)
        {
            cacheService.SetValue(cacheKey, quizDto with { GenerationGuidance = null }, PublicQuizCacheDuration);
        }

        return quizDto;
    }
}