using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.RemoteControl;

/// <summary>
/// What the host screen is currently showing, relayed to the paired remote (the host's phone).
/// Contains host-only information (song and answer) on purpose: only paired remotes receive it.
/// </summary>
public sealed record RemoteStatus
{
    public const int MaxTextLength = 300;
    public const int MaxNumber = 10_000;

    public string? QuizTitle { get; init; }

    /// <summary>"single" (one screen) or "phone" (players answer on their phones).</summary>
    public string? Mode { get; init; }

    /// <summary>Stage or phase label, e.g. "intro", "question", "reveal", "Lobby", "Scoreboard".</summary>
    public string? Stage { get; init; }

    public string? SectionTitle { get; init; }
    public int? QuestionNumber { get; init; }
    public int? TotalQuestions { get; init; }
    public bool IsPlaying { get; init; }
    public bool Revealed { get; init; }
    public string? SongTitle { get; init; }
    public string? SongArtist { get; init; }
    public string? Answer { get; init; }
    public bool CanGoPrevious { get; init; }
    public bool CanGoNext { get; init; }

    /// <summary>Phone mode: players' time away from the game page, for the host's remote only.</summary>
    public IReadOnlyList<RemoteAwayEntry>? Away { get; init; }

    /// <summary>The song volume on the host screen (or its paired TV), 0..1, for the remote's volume buttons.</summary>
    public double? Volume { get; init; }

    /// <summary>The game is paused ("Pausa"), so the remote shows "Fortsätt".</summary>
    public bool Paused { get; init; }

    public Result Validate()
    {
        string?[] texts = [QuizTitle, Stage, SectionTitle, SongTitle, SongArtist, Answer];
        if (texts.Any(t => t is { Length: > MaxTextLength }))
        {
            return Result.Failure(RemoteControlErrors.InvalidStatus);
        }

        if (Mode is not (null or "single" or "phone"))
        {
            return Result.Failure(RemoteControlErrors.InvalidStatus);
        }

        int?[] numbers = [QuestionNumber, TotalQuestions];
        if (numbers.Any(n => n is < 0 or > MaxNumber))
        {
            return Result.Failure(RemoteControlErrors.InvalidStatus);
        }

        if (Volume is { } volume && (!double.IsFinite(volume) || volume is < 0 or > 1))
        {
            return Result.Failure(RemoteControlErrors.InvalidStatus);
        }

        return Away is null || (Away.Count <= MaxAwayEntries && Away.All(a => a.IsValid()))
            ? Result.Success()
            : Result.Failure(RemoteControlErrors.InvalidStatus);
    }

    public const int MaxAwayEntries = 50;
}

/// <summary>One player's time away, relayed from the host screen to its remote.</summary>
public sealed record RemoteAwayEntry
{
    public const int MaxNicknameLength = 40;
    public const int MaxSeconds = 86_400;

    public string Nickname { get; init; } = string.Empty;
    public int TotalSeconds { get; init; }
    public int QuestionSeconds { get; init; }
    public bool IsAwayNow { get; init; }

    public bool IsValid() =>
        Nickname.Length is > 0 and <= MaxNicknameLength
        && TotalSeconds is >= 0 and <= MaxSeconds
        && QuestionSeconds is >= 0 and <= MaxSeconds;
}

/// <summary>Commands a paired remote may send to its screen.</summary>
public static class RemoteCommands
{
    public const string Next = "next";
    public const string Previous = "previous";
    public const string Reveal = "reveal";
    public const string TogglePlay = "togglePlay";
    public const string Scoreboard = "scoreboard";
    public const string Start = "start";
    public const string VolumeUp = "volumeUp";
    public const string VolumeDown = "volumeDown";
    public const string Pause = "pause";
    public const string Resume = "resume";

    private static readonly HashSet<string> Allowed =
        new(StringComparer.Ordinal) { Next, Previous, Reveal, TogglePlay, Scoreboard, Start, VolumeUp, VolumeDown, Pause, Resume };

    public static bool IsAllowed(string? command) => command is not null && Allowed.Contains(command);
}
