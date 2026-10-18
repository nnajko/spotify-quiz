namespace Application.Features.LiveGames;

/// <summary>
/// What a paired TV shows: the shared game screen everyone in the room sees. Built for a
/// display-only client that never logs in, so it holds no host-only data (time away, player
/// keys, score controls) and no correct answers before a question is revealed.
/// </summary>
public sealed record LiveGameTvView
{
    public required string Code { get; init; }
    public required string QuizTitle { get; init; }

    /// <summary>1 for the first round; each "Kör igen" on the same game adds one.</summary>
    public int RoundNumber { get; init; } = 1;
    public required LiveGamePhase Phase { get; init; }

    /// <summary>Ready phase: whether the host has started the 3-2-1 countdown to the first question.</summary>
    public bool CountdownStarted { get; init; }

    /// <summary>The host paused the game ("Pausa"); timers and answers are frozen.</summary>
    public bool Paused { get; init; }

    /// <summary>When the pause started, or null.</summary>
    public DateTimeOffset? PausedAt { get; init; }

    /// <summary>When a requested resume takes effect (after a 3-2-1), or null.</summary>
    public DateTimeOffset? ResumeAt { get; init; }

    /// <summary>While paused during a multiple-choice question: the frozen seconds left.</summary>
    public int? PausedSecondsLeft { get; init; }
    public required int CurrentIndex { get; init; }
    public required int TotalQuestions { get; init; }
    public required bool HasDecisiveQuestion { get; init; }
    public required bool TeamMode { get; init; }
    public required LiveGameExtras Extras { get; init; }
    public LiveGameMode Mode { get; init; }
    public int? FinalRoundStartIndex { get; init; }
    public required bool IsFinalRound { get; init; }
    public required bool HasYearStep { get; init; }

    /// <summary>The current question's id, so the TV can restart its clip and countdown per question.</summary>
    public Guid? CurrentQuestionId { get; init; }
    public string? SectionTitle { get; init; }

    /// <summary>The question text (classic and trivia). Empty for party questions, which ask about the song itself.</summary>
    public string? QuestionText { get; init; }

    /// <summary>Party questions: "Title" or "Artist".</summary>
    public string? Prompt { get; init; }

    /// <summary>The four options of a multiple-choice question, never marked before the reveal.</summary>
    public IReadOnlyList<string>? Options { get; init; }

    /// <summary>The song clip the TV plays for the current question, if any.</summary>
    public string? PreviewUrl { get; init; }

    /// <summary>Whole seconds left of an open multiple-choice question's answer window (for the countdown).</summary>
    public int? SecondsLeft { get; init; }

    /// <summary>The server's clock when this view was built, so clients can correct for clock skew.</summary>
    public required DateTimeOffset ServerNow { get; init; }

    /// <summary>When the open multiple-choice question opened (null otherwise); the countdown and the song follow it.</summary>
    public DateTimeOffset? QuestionOpenedAt { get; init; }

    /// <summary>How long multiple-choice questions stay open in this game: 30 s for party (the clip), 20 s for trivia.</summary>
    public required double AnswerWindowSeconds { get; init; }

    // Only once the current question is revealed:
    public int? CorrectOption { get; init; }
    public IReadOnlyList<int>? OptionCounts { get; init; }
    public string? CorrectArtist { get; init; }
    public string? CorrectAnswer { get; init; }
    public string? SongTitle { get; init; }
    public int? CorrectYear { get; init; }
    public required IReadOnlyList<LiveGameTvAnswer> Results { get; init; }

    public required int AnsweredCount { get; init; }
    public required IReadOnlyList<LiveGameTvPlayer> Players { get; init; }
    public required IReadOnlyList<LiveGameTeamScore> Teams { get; init; }
    public string? DecisiveQuestion { get; init; }
    public string? DecisiveAnswer { get; init; }
    public required IReadOnlyList<LiveGameDecisiveAnswer> DecisiveAnswers { get; init; }
}

/// <summary>A player as the TV shows them: name, score and progress, nothing host-only.</summary>
public sealed record LiveGameTvPlayer
{
    public required Guid Id { get; init; }
    public required string Nickname { get; init; }
    public string? Team { get; init; }
    public required int Score { get; init; }
    public required int Rank { get; init; }
    public int? PreviousRank { get; init; }
    public required int LastQuestionPoints { get; init; }
    public required bool Connected { get; init; }
    public required bool HasAnswered { get; init; }

    /// <summary>Points over all rounds of the evening, including this one.</summary>
    public int EveningScore { get; init; }
}

/// <summary>One player's answer to the revealed question.</summary>
public sealed record LiveGameTvAnswer
{
    public required Guid PlayerId { get; init; }
    public required string Nickname { get; init; }
    public required string Artist { get; init; }
    public required string Answer { get; init; }
    public required bool ArtistCorrect { get; init; }
    public required bool AnswerCorrect { get; init; }
    public int? Year { get; init; }
    public int? Choice { get; init; }
    public required int Points { get; init; }
    public required LiveGamePointsBreakdown Breakdown { get; init; }
}
