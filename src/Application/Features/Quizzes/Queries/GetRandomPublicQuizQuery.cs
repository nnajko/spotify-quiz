using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Queries;

public sealed record RandomPublicQuizDto(Guid QuizId);

/// <summary>
/// "Slumpa ett quiz" on the play page: one published quiz of the given kind, picked at random.
/// Quizzes the players clearly disliked are skipped, and for music quizzes one where most songs
/// have a preview is preferred, so the round is actually playable.
/// </summary>
public sealed record GetRandomPublicQuizQuery(QuizKind Kind) : IQuery<RandomPublicQuizDto>;

internal sealed class GetRandomPublicQuizQueryHandler(IApplicationDbContext context)
    : IQueryHandler<GetRandomPublicQuizQuery, RandomPublicQuizDto>
{
    /// <summary>How many random candidates to look at before settling for the best of them.</summary>
    internal const int Candidates = 10;

    /// <summary>Quizzes with at least this many votes and a lower average are left out.</summary>
    private const int MinRatingsToJudge = 3;
    private const double MinAverage = 3.0;

    /// <summary>A music quiz counts as playable when at least this share of its songs has a preview.</summary>
    internal const double PlayablePreviewShare = 0.7;

    public async Task<Result<RandomPublicQuizDto>> Handle(GetRandomPublicQuizQuery query, CancellationToken cancellationToken = default)
    {
        var candidateIds = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.PublicationStatus == PublicationStatus.Approved && !q.IsPartyOnly && q.Kind == query.Kind)
            .Where(q => q.RatingCount < MinRatingsToJudge || q.RatingAverage == null || q.RatingAverage >= MinAverage)
            .OrderBy(_ => Guid.NewGuid())
            .Select(q => q.Id)
            .Take(Candidates)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (candidateIds.Count == 0)
        {
            return Result.Failure<RandomPublicQuizDto>(QuizErrors.NotFound);
        }

        // Trivia has no audio, so any candidate will do
        if (query.Kind != QuizKind.Music)
        {
            return new RandomPublicQuizDto(candidateIds[0]);
        }

        var songsWithPreview = context.Songs.Where(s => s.PreviewUrl != null && s.PreviewUrl != string.Empty).Select(s => s.Id);
        var stats = await context.Quizzes
            .AsNoTracking()
            .Where(q => candidateIds.Contains(q.Id))
            .Select(q => new
            {
                q.Id,
                Total = q.Sections.SelectMany(s => s.Questions).Count(),
                WithPreview = q.Sections.SelectMany(s => s.Questions).Count(question => songsWithPreview.Contains(question.SongId))
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Keep the random order: the first playable candidate wins, otherwise the one with the most previews
        var ranked = candidateIds
            .Select(id => stats.Find(s => s.Id == id))
            .Where(s => s is not null && s.Total > 0)
            .Select(s => (s!.Id, Share: (double)s.WithPreview / s.Total))
            .ToList();
        if (ranked.Count == 0)
        {
            return Result.Failure<RandomPublicQuizDto>(QuizErrors.NotFound);
        }

        var playable = ranked.FirstOrDefault(r => r.Share >= PlayablePreviewShare);
        return new RandomPublicQuizDto(playable.Id != Guid.Empty ? playable.Id : ranked.MaxBy(r => r.Share).Id);
    }
}
