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
        return numbers.Any(n => n is < 0 or > MaxNumber)
            ? Result.Failure(RemoteControlErrors.InvalidStatus)
            : Result.Success();
    }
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

    private static readonly HashSet<string> Allowed =
        new(StringComparer.Ordinal) { Next, Previous, Reveal, TogglePlay, Scoreboard, Start };

    public static bool IsAllowed(string? command) => command is not null && Allowed.Contains(command);
}
