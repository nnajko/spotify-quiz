using Application.Common.DTOs;

using Domain.Entities;

namespace Application.Features.DailyChallenges;

internal static class DailyChallengeMapping
{
    public static DailyChallengeDto ToDto(DailyChallenge challenge, DailyChallengeResult? result, DateTimeOffset now) => new()
    {
        Number = challenge.Number,
        Date = challenge.Date,
        NextChallengeAt = DailyChallengeCalendar.NextChallengeStartsAt(now),
        Songs = challenge.Songs
            .OrderBy(s => s.Position)
            .Select(s => new DailyChallengeSongDto { Position = s.Position, PreviewUrl = s.Song?.PreviewUrl })
            .ToList(),
        Progress = ToProgress(challenge, result)
    };

    public static DailyProgressDto ToProgress(DailyChallenge challenge, DailyChallengeResult? result)
    {
        var marks = result?.Marks ?? new string(DailyChallengeResult.Unanswered, DailyChallenge.SongCount);
        var reveals = challenge.Songs
            .OrderBy(s => s.Position)
            .Where(s => s.Position <= marks.Length && marks[s.Position - 1] != DailyChallengeResult.Unanswered)
            .Select(s => ToReveal(s, marks[s.Position - 1]))
            .ToList();

        return new DailyProgressDto
        {
            Marks = marks,
            Completed = result?.CompletedAt is not null,
            Score = result?.Score ?? 0,
            Reveals = reveals
        };
    }

    public static DailySongRevealDto ToReveal(DailyChallengeSong slot, char mark) => new()
    {
        Position = slot.Position,
        Mark = mark.ToString(),
        ArtistCorrect = mark is DailyChallengeResult.BothCorrect or DailyChallengeResult.ArtistOnly,
        TitleCorrect = mark is DailyChallengeResult.BothCorrect or DailyChallengeResult.TitleOnly,
        Artist = slot.Song?.Artist ?? string.Empty,
        Title = slot.Song?.Title ?? string.Empty,
        Album = slot.Song?.Album ?? string.Empty,
        Year = slot.Song?.Year ?? 0,
        SpotifyTrackId = slot.Song?.Identifier ?? string.Empty
    };

    public static char MarkFor(bool artistCorrect, bool titleCorrect) => (artistCorrect, titleCorrect) switch
    {
        (true, true) => DailyChallengeResult.BothCorrect,
        (true, false) => DailyChallengeResult.ArtistOnly,
        (false, true) => DailyChallengeResult.TitleOnly,
        _ => DailyChallengeResult.NoneCorrect
    };
}
