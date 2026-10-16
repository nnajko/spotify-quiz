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

    /// <summary>"Gissa året" guess, when the song has a year step and the player made one.</summary>
    public int? Year { get; init; }
}

/// <summary>
/// Scores a finished solo play of an approved quiz on the server, from the raw answers. Uses
/// the same rules as the results page: 1 point for the exact question answer, 1 point for a
/// fuzzy-matched artist, doubled in the final round when the quiz has two or more rounds.
/// "Gissa året" points (3/2/1, also doubled in the final) are returned separately and don't
/// count on the leaderboard, since the year step can be turned off.
/// Logged-in players keep their best score on the quiz leaderboard; anonymous players get their
/// score and the rank it would have.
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

        var sections = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == command.QuizId)
            .SelectMany(q => q.Sections)
            .Select(section => new
            {
                section.Id,
                section.Order,
                section.Created,
                Questions = section.Questions.Select(question => new { question.Id, question.SongId, question.SongAnswer }).ToList(),
                Trivia = section.TriviaQuestions.Select(question => new { question.Id, question.CorrectAnswer }).ToList()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var songIds = sections.SelectMany(s => s.Questions).Select(q => q.SongId).Distinct().ToList();
        var songs = await context.Songs
            .AsNoTracking()
            .Where(song => songIds.Contains(song.Id))
            .Select(song => new SongRow(song.Id, song.Artist, song.Year, song.IsYearReliable))
            .ToDictionaryAsync(song => song.Id, cancellationToken)
            .ConfigureAwait(false);

        // Rounds in play order (same order as the quiz page); empty sections aren't rounds.
        var orderedSections = sections
            .Where(s => s.Questions.Count > 0 || s.Trivia.Count > 0)
            .OrderBy(s => s.Order)
            .ThenBy(s => s.Created)
            .ToList();
        // Trivia questions are multiple choice: the answer is the chosen option's text, worth one
        // point like a correct question answer, and there is no artist part.
        var rows = orderedSections
            .SelectMany(section => section.Questions.Select(question => new
            {
                SectionId = section.Id,
                question.Id,
                question.SongAnswer,
                Song = songs.GetValueOrDefault(question.SongId),
                IsTrivia = false
            }).Concat(section.Trivia.Select(question => new
            {
                SectionId = section.Id,
                question.Id,
                SongAnswer = question.CorrectAnswer,
                Song = (SongRow?)null,
                IsTrivia = true
            })))
            .ToList();

        var byId = rows.GroupBy(q => q.Id).ToDictionary(g => g.Key, g => g.First());
        if (command.Answers.Keys.Any(id => !byId.ContainsKey(id)))
        {
            return Result.Failure<QuizScoreResultDto>(QuizScoreErrors.UnknownQuestion);
        }

        var now = timeProvider.GetUtcNow();

        // The last round counts double when there are at least two.
        Guid? finalRound = orderedSections.Count >= 2 ? orderedSections[^1].Id : null;

        // Count every question occurrence, like the results page (a question can't appear twice
        // in practice, but this keeps both sides identical).
        var correctAnswers = 0;
        var correctArtists = 0;
        var points = 0;
        var maxPoints = 0;
        var yearPoints = 0;
        var maxYearPoints = 0;
        foreach (var row in rows)
        {
            var multiplier = row.SectionId == finalRound ? 2 : 1;
            command.Answers.TryGetValue(row.Id, out var answer);
            var answerCorrect = answer is not null && FuzzyMatcher.IsExactMatch(answer.Answer, row.SongAnswer);
            var artistCorrect = !row.IsTrivia && answer is not null && FuzzyMatcher.IsArtistMatch(answer.Artist, row.Song?.Artist);
            correctAnswers += answerCorrect ? 1 : 0;
            correctArtists += artistCorrect ? 1 : 0;
            points += ((answerCorrect ? 1 : 0) + (artistCorrect ? 1 : 0)) * multiplier;
            maxPoints += (row.IsTrivia ? 1 : 2) * multiplier;

            var year = row.Song is null
                ? null
                : YearGuessScoring.EligibleYear(row.Song.Year, row.Song.IsYearReliable, now.Year);
            if (year is not null)
            {
                maxYearPoints += YearGuessScoring.ExactPoints * multiplier;
                yearPoints += YearGuessScoring.Points(YearGuessScoring.Normalize(answer?.Year, now.Year), year) * multiplier;
            }
        }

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
            YearPoints = yearPoints,
            MaxYearPoints = maxYearPoints,
            IsPersonalBest = isPersonalBest,
            Listed = listed,
            Rank = better + 1
        };
    }
}

internal sealed record SongRow(Guid Id, string Artist, int Year, bool IsYearReliable);
