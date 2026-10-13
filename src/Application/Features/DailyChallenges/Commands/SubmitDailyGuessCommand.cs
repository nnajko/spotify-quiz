using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.Scoring;

using Domain.Entities;

using FluentValidation;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.DailyChallenges.Commands;

/// <summary>
/// Answers one song of today's challenge. The first answer for a position is final: answering
/// the same position again returns the stored result without re-scoring, so a retried request
/// is harmless and a player can't keep guessing after seeing the answer.
/// </summary>
public sealed record SubmitDailyGuessCommand : ICommand<DailyGuessResultDto>
{
    public string? PlayerKey { get; init; }
    public required int Position { get; init; }
    public string? Artist { get; init; }
    public string? Title { get; init; }
}

internal sealed class SubmitDailyGuessCommandValidator : AbstractValidator<SubmitDailyGuessCommand>
{
    public SubmitDailyGuessCommandValidator()
    {
        RuleFor(x => x.Position).InclusiveBetween(1, DailyChallenge.SongCount);
        RuleFor(x => x.Artist).MaximumLength(200);
        RuleFor(x => x.Title).MaximumLength(200);
        RuleFor(x => x.PlayerKey).MaximumLength(64);
    }
}

internal sealed class SubmitDailyGuessCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    TimeProvider timeProvider
) : ICommandHandler<SubmitDailyGuessCommand, DailyGuessResultDto>
{
    public async Task<Result<DailyGuessResultDto>> Handle(SubmitDailyGuessCommand command, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        string? playerKey = null;
        if (userId is null)
        {
            if (!DailyPlayer.IsValidKey(command.PlayerKey))
            {
                return Result.Failure<DailyGuessResultDto>(DailyChallengeErrors.PlayerKeyRequired);
            }

            playerKey = command.PlayerKey;
        }

        var now = timeProvider.GetUtcNow();
        var today = DailyChallengeCalendar.StockholmDate(now);

        var challengeResult = await DailyChallengeStore.GetOrCreateAsync(context, today, cancellationToken).ConfigureAwait(false);
        if (challengeResult.IsFailure)
        {
            return Result.Failure<DailyGuessResultDto>(challengeResult.ApplicationError);
        }

        var challenge = challengeResult.Value;
        var slot = challenge.Songs.FirstOrDefault(s => s.Position == command.Position);
        if (slot?.Song is null)
        {
            return Result.Failure<DailyGuessResultDto>(DailyChallengeErrors.InvalidPosition);
        }

        var result = await DailyPlayer.FindResultAsync(context, challenge.Id, userId, playerKey, cancellationToken).ConfigureAwait(false);
        if (result is null)
        {
            result = new DailyChallengeResult
            {
                DailyChallengeId = challenge.Id,
                ChallengeDate = challenge.Date,
                UserId = userId,
                PlayerKey = playerKey,
                StartedAt = now
            };
            context.DailyChallengeResults.Add(result);
        }

        var index = command.Position - 1;
        var existingMark = result.Marks[index];
        if (existingMark != DailyChallengeResult.Unanswered)
        {
            return new DailyGuessResultDto
            {
                Reveal = DailyChallengeMapping.ToReveal(slot, existingMark),
                Progress = DailyChallengeMapping.ToProgress(challenge, result)
            };
        }

        // Same rules as quick play: fuzzy match for both artist and title.
        var artistCorrect = FuzzyMatcher.IsArtistMatch(command.Artist?.Trim(), slot.Song.Artist);
        var titleCorrect = FuzzyMatcher.IsArtistMatch(command.Title?.Trim(), slot.Song.Title);
        var mark = DailyChallengeMapping.MarkFor(artistCorrect, titleCorrect);

        var marks = result.Marks.ToCharArray();
        marks[index] = mark;
        result.Marks = new string(marks);
        if (!result.Marks.Contains(DailyChallengeResult.Unanswered, StringComparison.Ordinal))
        {
            result.CompletedAt = now;
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // A parallel first guess created this player's row at the same moment (unique index).
            // Ask the client to retry; the retry finds the existing row.
            return Result.Failure<DailyGuessResultDto>(DailyChallengeErrors.AlreadyAnswered);
        }

        return new DailyGuessResultDto
        {
            Reveal = DailyChallengeMapping.ToReveal(slot, mark),
            Progress = DailyChallengeMapping.ToProgress(challenge, result)
        };
    }
}
