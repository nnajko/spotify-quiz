namespace Application.Features.LiveGames;

/// <summary>Full game state for the host screen. Includes everyone's answers once revealed.</summary>
public sealed record LiveGameHostView
{
    public required string Code { get; init; }
    public required Guid QuizId { get; init; }
    public string QuizTitle { get; init; } = string.Empty;

    /// <summary>1 for the first round; each "Kör igen" on the same game adds one.</summary>
    public int RoundNumber { get; init; } = 1;

    /// <summary>The server's clock when this view was built, so clients can correct for clock skew.</summary>
    public required DateTimeOffset ServerNow { get; init; }

    /// <summary>When the open multiple-choice question opened (null otherwise); the countdown and the song follow it.</summary>
    public DateTimeOffset? QuestionOpenedAt { get; init; }

    /// <summary>How long multiple-choice questions stay open in this game: 30 s for party (the clip), 20 s for trivia.</summary>
    public required double AnswerWindowSeconds { get; init; }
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

    /// <summary>First question of the double-points final round (for the "Final" intro), or null.</summary>
    public int? FinalRoundStartIndex { get; init; }
    public required bool IsFinalRound { get; init; }

    /// <summary>Whether the current question has a year step.</summary>
    public required bool HasYearStep { get; init; }

    /// <summary>The current song's year once the question is revealed.</summary>
    public int? CorrectYear { get; init; }

    public LiveGameMode Mode { get; init; }

    /// <summary>
    /// The current question's id. Party games skip songs without a preview clip, so the index
    /// doesn't always match the quiz's own question order; the host screen looks questions up by id.
    /// </summary>
    public Guid? CurrentQuestionId { get; init; }

    /// <summary>Party questions: "Title" or "Artist". Null for other questions.</summary>
    public string? Prompt { get; init; }

    /// <summary>The current multiple-choice question's four options (A–D). Null for typed questions.</summary>
    public IReadOnlyList<string>? Options { get; init; }

    /// <summary>Index of the right option, only once the question is revealed (the TV is visible to everyone).</summary>
    public int? CorrectOption { get; init; }

    /// <summary>How many players picked each option, only once the question is revealed.</summary>
    public IReadOnlyList<int>? OptionCounts { get; init; }

    /// <summary>The current question's song clip as the game holds it (expiring links were refreshed when the game was created).</summary>
    public string? PreviewUrl { get; init; }

    /// <summary>The next question's clip, so the host screen can load it in advance.</summary>
    public string? NextPreviewUrl { get; init; }
    public required IReadOnlyList<LiveGameTeamScore> Teams { get; init; }
    public required IReadOnlyList<LiveGamePlayerSummary> Players { get; init; }
    public required int AnsweredCount { get; init; }
    public required IReadOnlyList<LiveGameAnswerResult> Results { get; init; }
    public required IReadOnlyList<LiveGameDecisiveAnswer> DecisiveAnswers { get; init; }
}

/// <summary>
/// One player's view. Never contains correct answers for a question that is still open.
/// </summary>
public sealed record LiveGamePlayerView
{
    public required string Code { get; init; }
    public required string QuizTitle { get; init; }

    /// <summary>1 for the first round; each "Kör igen" on the same game adds one.</summary>
    public int RoundNumber { get; init; } = 1;

    /// <summary>The server's clock when this view was built, so clients can correct for clock skew.</summary>
    public required DateTimeOffset ServerNow { get; init; }

    /// <summary>When the open multiple-choice question opened (null otherwise); the countdown and the song follow it.</summary>
    public DateTimeOffset? QuestionOpenedAt { get; init; }

    /// <summary>How long multiple-choice questions stay open in this game: 30 s for party (the clip), 20 s for trivia.</summary>
    public required double AnswerWindowSeconds { get; init; }

    /// <summary>The quiz id when the quiz is published (for share links), otherwise null.</summary>
    public Guid? PublicQuizId { get; init; }

    public required Guid PlayerId { get; init; }
    public required string Nickname { get; init; }
    public string? Team { get; init; }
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
    public string? SectionTitle { get; init; }
    public string? QuestionText { get; init; }
    public required LiveGameExtras Extras { get; init; }

    /// <summary>Whether the current question asks for the song's year.</summary>
    public required bool HasYearStep { get; init; }

    /// <summary>Whether the current question is in the double-points final round.</summary>
    public required bool IsFinalRound { get; init; }
    public required bool HasAnswered { get; init; }

    public LiveGameMode Mode { get; init; }

    /// <summary>Party questions: "Title" or "Artist". Null for other questions.</summary>
    public string? Prompt { get; init; }

    /// <summary>The current multiple-choice question's four options. Never says which is right before the reveal.</summary>
    public IReadOnlyList<string>? Options { get; init; }

    /// <summary>The option this player locked in for the current question, if any.</summary>
    public int? YourChoice { get; init; }
    public LiveGamePlayerResult? Result { get; init; }
    public required int Score { get; init; }
    public required int Rank { get; init; }

    /// <summary>Rank before the last revealed question, or null when no question has been revealed.</summary>
    public int? PreviousRank { get; init; }

    /// <summary>Points from the last revealed question (0 before any reveal).</summary>
    public required int LastQuestionPoints { get; init; }

    /// <summary>The closest player above this one, for "4 poäng efter Anna"; null when leading.</summary>
    public LiveGameAheadEntry? Ahead { get; init; }

    /// <summary>Points over all rounds of the evening, including this one (equals Score in round 1).</summary>
    public int EveningScore { get; init; }

    /// <summary>Place by <see cref="EveningScore"/> (equal scores share a place).</summary>
    public int EveningRank { get; init; } = 1;

    public required int PlayerCount { get; init; }
    public required IReadOnlyList<LiveGameLeaderboardEntry> Leaderboard { get; init; }
    public required IReadOnlyList<LiveGameTeamScore> Teams { get; init; }
    public string? DecisiveQuestion { get; init; }
    public string? DecisiveAnswer { get; init; }
}

public sealed record LiveGamePlayerResult
{
    public string? CorrectArtist { get; init; }
    public required string CorrectAnswer { get; init; }
    public string? SongTitle { get; init; }
    public string? YourArtist { get; init; }
    public string? YourAnswer { get; init; }
    public required bool ArtistCorrect { get; init; }
    public required bool AnswerCorrect { get; init; }
    public int? CorrectYear { get; init; }
    public int? YourYear { get; init; }

    /// <summary>Multiple choice: the right option and the one this player picked.</summary>
    public int? CorrectOption { get; init; }
    public int? YourChoice { get; init; }
    public required int Points { get; init; }
    public required LiveGamePointsBreakdown Breakdown { get; init; }
}

public sealed record LiveGamePlayerSummary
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

    // Host only: time this player's game page was hidden (other tab or app, locked screen) or
    // disconnected while questions were open. Never part of any player or public view.
    public required bool IsAwayNow { get; init; }
    public required int AwaySecondsTotal { get; init; }
    public required int AwaySecondsThisQuestion { get; init; }
}

public sealed record LiveGameTeamScore
{
    public required string Name { get; init; }
    public required int Score { get; init; }
    public required int PlayerCount { get; init; }
    public required int Rank { get; init; }
    public int? PreviousRank { get; init; }
    public required int LastQuestionPoints { get; init; }

    /// <summary>Points over all rounds of the evening, including this one.</summary>
    public int EveningScore { get; init; }
}

/// <summary>The player directly above someone on the leaderboard.</summary>
public sealed record LiveGameAheadEntry
{
    public required string Nickname { get; init; }
    public required int Score { get; init; }
}

public sealed record LiveGameLeaderboardEntry
{
    public required string Nickname { get; init; }
    public string? Team { get; init; }
    public required int Score { get; init; }

    /// <summary>Points over all rounds of the evening, including this one.</summary>
    public int EveningScore { get; init; }
}

public sealed record LiveGameAnswerResult
{
    public required Guid PlayerId { get; init; }
    public required string Nickname { get; init; }
    public required string Artist { get; init; }
    public required string Answer { get; init; }
    public required bool ArtistCorrect { get; init; }
    public required bool AnswerCorrect { get; init; }
    public int? Year { get; init; }

    /// <summary>Multiple choice: the option the player picked.</summary>
    public int? Choice { get; init; }
    public required int Points { get; init; }
    public required LiveGamePointsBreakdown Breakdown { get; init; }
}

public sealed record LiveGameDecisiveAnswer
{
    public required string Nickname { get; init; }
    public required string Answer { get; init; }
}

/// <summary>Public info about a game, used by the join page to validate a code.</summary>
public sealed record LiveGameInfoDto
{
    public required string Code { get; init; }
    public required string QuizTitle { get; init; }
    public required bool AcceptingPlayers { get; init; }
    public required int PlayerCount { get; init; }
    public required IReadOnlyList<string> Teams { get; init; }
    public required LiveGameExtras Extras { get; init; }
    public LiveGameMode Mode { get; init; }
}

public sealed record CreatedLiveGameDto
{
    public required string Code { get; init; }
    public required string HostKey { get; init; }
}
