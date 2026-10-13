using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.Scoring;

using Domain.Entities;
using Domain.Enums;

using FluentValidation;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizScores.Commands;

public sealed record QuizScoreAnswer
{
    public string? Answer { get; init; }
    public string? Artist { get; init; }
}

/// <summary>
/// Scores a finished solo play of an approved quiz on the server, from the raw answers. Uses
/// the same rules as the results page: 1 point for the exact question answer, 1 point for a
/// fuzzy-matched artist. Logged-in players keep their best score on the quiz leaderboard;
/// anonymous players get their score and the rank it would have.
/// </summary>
public sealed record SubmitQuizScoreCommand : ICommand<QuizScoreResultDto>
{
    public const int MaxAnswers = 1000;

    public required Guid QuizId { get; init; }
    public required IReadOnlyDictionary<Guid, QuizScoreAnswer> Answers { get; init; }
}

internal sealed class SubmitQuizScoreCommandValidator : AbstractValidator<SubmitQuizScoreCommand>
{
    public SubmitQuizScoreCommandValidator()
    {
        RuleFor(x => x.Answers).NotNull();
        RuleFor(x => x.Answers.Count).LessThanOrEqualTo(SubmitQuizScoreCommand.MaxAnswers).When(x => x.Answers is not null);
        RuleForEach(x => x.Answers.Values)
            .Must(a => (a.Answer?.Length ?? 0) <= 200 && (a.Artist?.Length ?? 0) <= 200)
            .WithMessage("Answers can be at most 200 characters.")
            .When(x => x.Answers is not null);
    }
}

internal sealed class SubmitQuizScoreCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    TimeProvider timeProvider
) : ICommandHandler<SubmitQuizScoreCommand, QuizScoreResultDto>
{
    public async Task<Result<QuizScoreResultDto>> Handle(SubmitQuizScoreCommand command, CancellationToken cancellationToken = default)
    {
        var quiz = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == command.QuizId)
            .Select(q => new { q.PublicationStatus })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        // Leaderboards only exist for public (approved) quizzes.
        if (quiz is null || quiz.PublicationStatus != PublicationStatus.Approved)
        {
            return Result.Failure<QuizScoreResultDto>(QuizErrors.NotFound);
        }

        var questions = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == command.QuizId)
            .SelectMany(q => q.Sections)
            .SelectMany(s => s.Questions)
            .Select(question => new
            {
                question.Id,
                question.SongAnswer,
                Artist = context.Songs.Where(song => song.Id == question.SongId).Select(song => song.Artist).FirstOrDefault()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var byId = questions.GroupBy(q => q.Id).ToDictionary(g => g.Key, g => g.First());
        if (command.Answers.Keys.Any(id => !byId.ContainsKey(id)))
        {
            return Result.Failure<QuizScoreResultDto>(QuizScoreErrors.UnknownQuestion);
        }

        // Count every question occurrence, like the results page (a question can't appear twice
        // in practice, but this keeps both sides identical).
        var correctAnswers = questions.Count(q =>
            command.Answers.TryGetValue(q.Id, out var a) && FuzzyMatcher.IsExactMatch(a.Answer, q.SongAnswer));
        var correctArtists = questions.Count(q =>
            command.Answers.TryGetValue(q.Id, out var a) && FuzzyMatcher.IsArtistMatch(a.Artist, q.Artist));
        var points = correctAnswers + correctArtists;
        var maxPoints = questions.Count * 2;

        var now = timeProvider.GetUtcNow();
        var isPersonalBest = false;
        var listed = false;

        if (currentUser.UserId is { } userId)
        {
            listed = true;
            var existing = await context.QuizScores
                .FirstOrDefaultAsync(s => s.QuizId == command.QuizId && s.UserId == userId, cancellationToken)
                .ConfigureAwait(false);

            if (existing is null)
            {
                context.QuizScores.Add(new QuizScore
                {
                    QuizId = command.QuizId,
                    UserId = userId,
                    Points = points,
                    MaxPoints = maxPoints,
                    AchievedAt = now,
                    Plays = 1
                });
                isPersonalBest = true;
            }
            else
            {
                existing.Plays++;
                if (points > existing.Points)
                {
                    existing.Points = points;
                    existing.MaxPoints = maxPoints;
                    existing.AchievedAt = now;
                    isPersonalBest = true;
                }
            }

            try
            {
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateException)
            {
                // Two submissions from the same user raced to create the row; the other one won.
                // The score is still returned, it just isn't stored twice.
                isPersonalBest = false;
            }
        }

        // Competition ranking: 1 + number of listed players with strictly more points.
        var others = context.QuizScores.AsNoTracking().Where(s => s.QuizId == command.QuizId && s.Points > points);
        if (currentUser.UserId is { } me)
        {
            others = others.Where(s => s.UserId != me);
        }

        var better = await others.CountAsync(cancellationToken).ConfigureAwait(false);

        return new QuizScoreResultDto
        {
            Points = points,
            MaxPoints = maxPoints,
            CorrectAnswers = correctAnswers,
            CorrectArtists = correctArtists,
            IsPersonalBest = isPersonalBest,
            Listed = listed,
            Rank = better + 1
        };
    }
}
