using System.Security.Cryptography;

using Application.Common.MultipleChoice;
using Application.Common.Scoring;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.LiveGames;

public enum LiveGamePhase
{
    Lobby = 0,
    Question = 1,
    Reveal = 2,
    Scoreboard = 3,
    Decisive = 4,
    DecisiveReveal = 5,
    Finished = 6,

    /// <summary>Short leaderboard between a revealed question and the next one.</summary>
    Standings = 7,

    /// <summary>
    /// "Get ready" screen between the lobby and the first question. The host starts a short
    /// countdown from here; the first question (and its timer) opens when the countdown ends.
    /// </summary>
    Ready = 8
}

/// <summary>How a game is played.</summary>
public enum LiveGameMode
{
    /// <summary>Music quiz: type the artist and answer the AI question about the song.</summary>
    Classic = 0,

    /// <summary>Music quiz as multiple choice: which song or which artist is playing, out of four.</summary>
    Party = 1,

    /// <summary>Trivia quiz: multiple-choice general knowledge questions, no songs.</summary>
    Trivia = 2
}

/// <summary>One quiz question flattened out of its section, in play order.</summary>
/// <param name="SectionIndex">Zero-based position of the question's section (round).</param>
/// <param name="Year">The song's checked original release year, or null when the song has no year step.</param>
/// <param name="Choice">The four options for a multiple-choice question (party and trivia), else null.</param>
/// <param name="Prompt">For party questions: whether the options are song titles or artists.</param>
/// <param name="PreviewUrl">The song's preview clip (played by a paired TV), if any.</param>
public sealed record LiveGameQuestion(
    Guid Id,
    string SectionTitle,
    string Question,
    string Answer,
    string? Artist,
    string? SongTitle,
    int SectionIndex = 0,
    int? Year = null,
    MultipleChoiceQuestion? Choice = null,
    PartyPrompt? Prompt = null,
    string? PreviewUrl = null)
{
    public bool IsMultipleChoice => Choice is not null;
}

/// <summary>Optional game extras the host picks when creating the game. All are on by default.</summary>
public sealed record LiveGameExtras
{
    public static readonly LiveGameExtras All = new();
    public static readonly LiveGameExtras None = new() { GuessYear = false, SpeedBonus = false, DoubleFinal = false };

    /// <summary>Players also guess the release year of songs whose year is checked.</summary>
    public bool GuessYear { get; init; } = true;

    /// <summary>Correct answers that arrive quickly earn bonus points.</summary>
    public bool SpeedBonus { get; init; } = true;

    /// <summary>Everything scored in the last round counts double (only with two or more rounds).</summary>
    public bool DoubleFinal { get; init; } = true;
}

/// <summary>Points for one answer, split by part so the reveal can show where they came from.</summary>
public sealed record LiveGamePointsBreakdown
{
    public static readonly LiveGamePointsBreakdown Zero = new();

    public int Artist { get; init; }
    public int Answer { get; init; }
    public int Year { get; init; }
    public int Speed { get; init; }

    /// <summary>2 in the double-points final round, otherwise 1. Applies to every part.</summary>
    public int Multiplier { get; init; } = 1;

    public int Total => (Artist + Answer + Year + Speed) * Multiplier;
}

/// <summary>
/// In-memory state of one phone-multiplayer game. Every public member takes the instance lock,
/// so the hub can call it from concurrent connections. Correct answers only leave this class
/// through <see cref="BuildHostView"/> and through a player's view once a question is revealed.
/// </summary>
public sealed class LiveGame
{
    public const int MaxPlayers = 50;
    public const int MaxNicknameLength = 20;
    public const int MaxAnswerLength = 200;
    public const int MaxTeams = 8;
    public const int MaxTeamNameLength = 24;
    public const int MaxScoreAdjustment = 100;

    internal const int PointsPerCorrectPart = 10;

    /// <summary>Year points are <see cref="YearGuessScoring"/>'s 3/2/1 times this (9/6/3), next to 10 per correct part.</summary>
    internal const int YearPointsScale = 3;

    /// <summary>Speed bonus for a correct artist or answer received in the first third / two thirds of the window.</summary>
    internal const int FastBonus = 4;
    internal const int QuickBonus = 2;
    internal static readonly TimeSpan SpeedBonusWindow = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Multiple choice: a correct answer is worth 10, plus up to 10 more the faster it comes
    /// (linearly down to 0 at the end of the question's answer window) when the speed bonus is on.
    /// </summary>
    internal const int MaxChoiceSpeedBonus = 10;

    /// <summary>
    /// How long a trivia question stays open (the countdown on the TV and phones). The server closes
    /// it on its own clock and reveals it; answers later than the window plus
    /// <see cref="AnswerGrace"/> (network latency) are rejected.
    /// </summary>
    internal static readonly TimeSpan ChoiceAnswerWindow = TimeSpan.FromSeconds(20);

    /// <summary>
    /// A party question stays open as long as its song clip plays (previews are 30 seconds), so the
    /// countdown and the music end together.
    /// </summary>
    internal static readonly TimeSpan PartyAnswerWindow = TimeSpan.FromSeconds(30);
    internal static readonly TimeSpan AnswerGrace = TimeSpan.FromMilliseconds(500);

    /// <summary>When everyone connected has answered, the reveal follows after this short beat.</summary>
    internal static readonly TimeSpan AllAnsweredBeat = TimeSpan.FromSeconds(1);

    /// <summary>Length of the 3-2-1 countdown between the Ready screen and the first question.</summary>
    internal static readonly TimeSpan StartCountdown = TimeSpan.FromSeconds(3);

    /// <summary>The 3-2-1 shown after "Fortsätt" before a paused question continues.</summary>
    internal static readonly TimeSpan ResumeCountdown = TimeSpan.FromSeconds(3);

    private const int LeaderboardSize = 5;

    /// <summary>Longest away time a phone may report on its own (when the server never saw it leave).</summary>
    internal static readonly TimeSpan MaxReportedAway = TimeSpan.FromHours(1);

    /// <summary>Away/back reports allowed per player per <see cref="AwayReportWindow"/>; extra ones are ignored.</summary>
    internal const int MaxAwayReportsPerWindow = 30;
    internal static readonly TimeSpan AwayReportWindow = TimeSpan.FromMinutes(1);

    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, LiveGamePlayer> _players = [];
    private readonly HashSet<Guid> _kickedPlayerIds = [];
    private readonly Dictionary<int, Dictionary<Guid, LiveGameAnswer>> _answers = [];
    private readonly HashSet<int> _revealed = [];
    private readonly Dictionary<Guid, string> _decisiveAnswers = [];
    private readonly Dictionary<string, int> _teamAdjustments = new(StringComparer.Ordinal);

    // Points from earlier rounds of the same evening (see StartNextRound). Not part of the round score.
    private readonly Dictionary<Guid, int> _eveningScores = [];
    private readonly Dictionary<string, int> _teamEveningScores = new(StringComparer.Ordinal);
    private int _roundNumber = 1;

    // When each question was open for answers. Away time only counts inside these windows.
    private readonly List<QuestionWindow> _questionWindows = [];

    private DateTimeOffset _questionOpenedAt;
    private DateTimeOffset _lastActivityAt;
    private LiveGamePhase _phase = LiveGamePhase.Lobby;
    private int _currentIndex = -1;

    // When the host started the 3-2-1 countdown on the Ready screen, or null.
    private DateTimeOffset? _countdownStartedAt;

    // When the last answer to the open question arrived (for the early "everyone answered" reveal).
    private DateTimeOffset? _lastAnswerAt;

    // Pause ("Pausa"): when the host paused, and when a requested resume takes effect (after the
    // 3-2-1), or null. While paused, timers, answers and away time are frozen.
    private DateTimeOffset? _pausedAt;
    private DateTimeOffset? _resumeAt;
    private bool _countdownWasRunning;

    public LiveGame(
        string code,
        Guid quizId,
        string quizTitle,
        Guid hostUserId,
        IReadOnlyList<LiveGameQuestion> questions,
        string? decisiveQuestion,
        string? decisiveAnswer,
        IReadOnlyList<string> teams,
        DateTimeOffset now,
        bool isPublicQuiz = false,
        LiveGameExtras? extras = null,
        LiveGameMode mode = LiveGameMode.Classic)
    {
        Code = code;
        QuizId = quizId;
        QuizTitle = quizTitle;
        HostUserId = hostUserId;
        HostKey = CreateSecret();
        Questions = questions;
        DecisiveQuestion = string.IsNullOrWhiteSpace(decisiveQuestion) ? null : decisiveQuestion.Trim();
        DecisiveAnswer = decisiveAnswer;
        Teams = teams;
        IsPublicQuiz = isPublicQuiz;
        Mode = mode;
        Extras = extras ?? LiveGameExtras.All;
        FinalRoundStartIndex = ComputeFinalRoundStart(questions, Extras);
        CreatedAt = now;
        _lastActivityAt = now;
    }

    public string Code { get; }
    public Guid QuizId { get; private set; }
    public string QuizTitle { get; private set; }
    public Guid HostUserId { get; }

    /// <summary>Secret the host's browser presents to control the game over the hub.</summary>
    public string HostKey { get; }

    public IReadOnlyList<LiveGameQuestion> Questions { get; private set; }
    public string? DecisiveQuestion { get; private set; }
    public string? DecisiveAnswer { get; private set; }
    public IReadOnlyList<string> Teams { get; }
    public bool TeamMode => Teams.Count > 0;

    /// <summary>Whether the quiz is published, so players may be linked to its public page.</summary>
    public bool IsPublicQuiz { get; private set; }

    public LiveGameExtras Extras { get; }

    public LiveGameMode Mode { get; private set; }

    /// <summary>Index of the first question of the double-points final round, or null when there is none.</summary>
    public int? FinalRoundStartIndex { get; private set; }

    public bool IsFinalRound(int index) => FinalRoundStartIndex is { } start && index >= start;

    /// <summary>1 for the first round; "Kör igen" on the same game increases it.</summary>
    public int RoundNumber
    {
        get { lock (_lock) { return _roundNumber; } }
    }

    private static int? ComputeFinalRoundStart(IReadOnlyList<LiveGameQuestion> questions, LiveGameExtras extras)
    {
        var roundCount = questions.Count == 0 ? 0 : questions.Max(q => q.SectionIndex) + 1;
        return extras.DoubleFinal && roundCount >= 2 ? IndexOfFirst(questions, roundCount - 1) : null;
    }

    /// <summary>Whether players are asked for the year of this question's song.</summary>
    public bool HasYearStep(int index) =>
        Extras.GuessYear && index >= 0 && index < Questions.Count && Questions[index].Year is not null && !Questions[index].IsMultipleChoice;
    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset LastActivityAt
    {
        get { lock (_lock) { return _lastActivityAt; } }
    }

    public LiveGamePhase Phase
    {
        get { lock (_lock) { return _phase; } }
    }

    /// <summary>Index into <see cref="Questions"/>; -1 while in the lobby.</summary>
    public int CurrentIndex
    {
        get { lock (_lock) { return _currentIndex; } }
    }

    public int PlayerCount
    {
        get { lock (_lock) { return _players.Count; } }
    }

    public bool IsHostKey(string? hostKey) =>
        hostKey is not null
        && CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(hostKey),
            System.Text.Encoding.UTF8.GetBytes(HostKey));

    // ──────────────────────────────────────────────
    // Players
    // ──────────────────────────────────────────────

    public Result<LiveGamePlayer> AddPlayer(string? nickname, string? team, DateTimeOffset now)
    {
        var name = nickname?.Trim() ?? string.Empty;
        if (name.Length == 0 || name.Length > MaxNicknameLength || !NicknameRules.IsAllowed(name))
        {
            return Result.Failure<LiveGamePlayer>(LiveGameErrors.InvalidNickname);
        }

        string? teamName = null;
        if (TeamMode)
        {
            teamName = Teams.FirstOrDefault(t => string.Equals(t, team?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (teamName is null)
            {
                return Result.Failure<LiveGamePlayer>(LiveGameErrors.InvalidTeam);
            }
        }

        lock (_lock)
        {
            if (_phase == LiveGamePhase.Finished)
            {
                return Result.Failure<LiveGamePlayer>(LiveGameErrors.GameFinished);
            }

            if (_players.Count >= MaxPlayers)
            {
                return Result.Failure<LiveGamePlayer>(LiveGameErrors.GameFull);
            }

            if (_players.Values.Any(p => string.Equals(p.Nickname, name, StringComparison.OrdinalIgnoreCase)))
            {
                return Result.Failure<LiveGamePlayer>(LiveGameErrors.NicknameTaken);
            }

            var player = new LiveGamePlayer(Guid.NewGuid(), CreateSecret(), name, teamName, now);
            _players[player.Id] = player;
            _lastActivityAt = now;
            return player;
        }
    }

    /// <summary>Returns the player if the id/key pair is valid and the player wasn't kicked.</summary>
    public LiveGamePlayer? FindPlayer(Guid playerId, string? playerKey)
    {
        lock (_lock)
        {
            if (playerKey is null || _kickedPlayerIds.Contains(playerId) || !_players.TryGetValue(playerId, out var player))
            {
                return null;
            }

            var matches = CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(playerKey),
                System.Text.Encoding.UTF8.GetBytes(player.Key));
            return matches ? player : null;
        }
    }

    public void SetPlayerConnection(Guid playerId, string? connectionId, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_players.TryGetValue(playerId, out var player))
            {
                player.ConnectionId = connectionId;
                if (connectionId is not null)
                {
                    EndAway(player, now, reportedAway: null);
                }

                _lastActivityAt = now;
            }
        }
    }

    /// <summary>Marks a player disconnected, but only if this connection is still the current one.</summary>
    public bool DisconnectPlayer(Guid playerId, string connectionId, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_players.TryGetValue(playerId, out var player) && player.ConnectionId == connectionId)
            {
                player.ConnectionId = null;

                // A dropped connection usually means the phone left the page (iOS suspends it)
                player.AwaySince ??= now;
                return true;
            }

            return false;
        }
    }

    public Result<string?> KickPlayer(Guid playerId, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (!_players.Remove(playerId, out var player))
            {
                return Result.Failure<string?>(LiveGameErrors.PlayerNotFound);
            }

            _kickedPlayerIds.Add(playerId);
            foreach (var answers in _answers.Values)
            {
                answers.Remove(playerId);
            }

            _decisiveAnswers.Remove(playerId);
            _lastActivityAt = now;
            return player.ConnectionId;
        }
    }

    public IReadOnlyList<(Guid PlayerId, string ConnectionId)> GetPlayerConnections()
    {
        lock (_lock)
        {
            return _players.Values
                .Where(p => p.ConnectionId is not null)
                .Select(p => (p.Id, p.ConnectionId!))
                .ToList();
        }
    }

    // ──────────────────────────────────────────────
    // Host flow
    // ──────────────────────────────────────────────

    public Result Start(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_phase != LiveGamePhase.Lobby)
            {
                return Result.Failure(LiveGameErrors.InvalidPhase);
            }

            EnterReady(now);
            return Result.Success();
        }
    }

    /// <summary>
    /// Advances the game: an open question is revealed first (so answers are scored and shown),
    /// otherwise the next question, the decisive question or the end follows.
    /// </summary>
    public Result Next(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_pausedAt is not null)
            {
                return Result.Failure(LiveGameErrors.Paused);
            }

            switch (_phase)
            {
                case LiveGamePhase.Lobby:
                    EnterReady(now);
                    break;
                case LiveGamePhase.Ready when _countdownStartedAt is null:
                    // TV and phones show 3-2-1; AdvanceTimers opens the first question when it ends
                    _countdownStartedAt = now;
                    break;
                case LiveGamePhase.Ready:
                    // Next during the countdown skips the rest of it
                    OpenFirstQuestionCore(now);
                    break;
                case LiveGamePhase.Question:
                    RevealCurrent(now);
                    break;
                case LiveGamePhase.Reveal when _currentIndex + 1 < Questions.Count:
                    // Show where everyone stands before the next question opens; the next
                    // question's timer (speed bonus) only starts when it actually opens.
                    _phase = LiveGamePhase.Standings;
                    break;
                case LiveGamePhase.Reveal:
                case LiveGamePhase.Scoreboard:
                case LiveGamePhase.Standings:
                    GoForwardFrom(_currentIndex, now);
                    break;
                case LiveGamePhase.Decisive:
                    _phase = LiveGamePhase.DecisiveReveal;
                    break;
                case LiveGamePhase.DecisiveReveal:
                    _phase = LiveGamePhase.Finished;
                    break;
                default:
                    return Result.Failure(LiveGameErrors.InvalidPhase);
            }

            _lastActivityAt = now;
            return Result.Success();
        }
    }

    /// <summary>
    /// Server-side timers, called a few times per second by the host process. Opens the first
    /// question when the Ready countdown ends, and reveals an open multiple-choice question when
    /// its answer window (plus grace) has run out, or shortly after everyone connected answered.
    /// Deadlines only apply while the game is still in that exact phase and question, so a manual
    /// reveal, Previous, Finish or skip implicitly cancels them. Returns true when the state changed.
    /// </summary>
    public bool AdvanceTimers(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_pausedAt is not null)
            {
                if (_resumeAt is { } resumeAt && now >= resumeAt)
                {
                    FinishResume(resumeAt);
                    return true;
                }

                return false;
            }

            if (_phase == LiveGamePhase.Ready && _countdownStartedAt is { } started && now >= started + StartCountdown)
            {
                OpenFirstQuestionCore(now);
                return true;
            }

            if (_phase != LiveGamePhase.Question || _currentIndex < 0 || !Questions[_currentIndex].IsMultipleChoice)
            {
                return false;
            }

            var expired = now >= _questionOpenedAt + AnswerWindow + AnswerGrace;
            if (expired || EveryoneAnswered(now))
            {
                RevealCurrent(now);
                return true;
            }

            return false;
        }
    }

    /// <summary>The server's answer deadline for the open multiple-choice question, or null.</summary>
    public DateTimeOffset? AnswerDeadline
    {
        get
        {
            lock (_lock)
            {
                return _pausedAt is null && _phase == LiveGamePhase.Question && _currentIndex >= 0 && Questions[_currentIndex].IsMultipleChoice
                    ? _questionOpenedAt + AnswerWindow
                    : null;
            }
        }
    }

    /// <summary>How long a multiple-choice question in this game stays open.</summary>
    internal TimeSpan AnswerWindow => Mode == LiveGameMode.Party ? PartyAnswerWindow : ChoiceAnswerWindow;

    // When the open multiple-choice question opened (for the clients' countdown and song sync), or null.
    private DateTimeOffset? OpenChoiceQuestionAt() =>
        _phase == LiveGamePhase.Question && _currentIndex >= 0 && _currentIndex < Questions.Count && Questions[_currentIndex].IsMultipleChoice
            ? _questionOpenedAt
            : null;

    // Everyone with a live connection has answered, and the short beat after the last answer has passed.
    private bool EveryoneAnswered(DateTimeOffset now)
    {
        var connected = _players.Values.Where(p => p.ConnectionId is not null).Select(p => p.Id).ToList();
        if (connected.Count == 0 || _lastAnswerAt is not { } last || now < last + AllAnsweredBeat)
        {
            return false;
        }

        return _answers.TryGetValue(_currentIndex, out var answers) && connected.All(answers.ContainsKey);
    }

    /// <summary>Goes back one question. Earlier questions are always shown revealed (no re-answering).</summary>
    public Result Previous(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_pausedAt is not null)
            {
                return Result.Failure(LiveGameErrors.Paused);
            }

            if (_phase == LiveGamePhase.Standings)
            {
                _phase = LiveGamePhase.Reveal;
                _lastActivityAt = now;
                return Result.Success();
            }

            if (_phase == LiveGamePhase.Ready)
            {
                _phase = LiveGamePhase.Lobby;
                _countdownStartedAt = null;
                _lastActivityAt = now;
                return Result.Success();
            }

            int target;
            if (_phase is LiveGamePhase.Decisive or LiveGamePhase.DecisiveReveal or LiveGamePhase.Finished)
            {
                target = Questions.Count - 1;
            }
            else if (_phase is LiveGamePhase.Question or LiveGamePhase.Reveal or LiveGamePhase.Scoreboard && _currentIndex > 0)
            {
                target = _currentIndex - 1;
            }
            else
            {
                return Result.Failure(LiveGameErrors.InvalidPhase);
            }

            if (target < 0)
            {
                return Result.Failure(LiveGameErrors.InvalidPhase);
            }

            CloseQuestionWindow(now);
            _currentIndex = target;
            if (_revealed.Contains(target))
            {
                _phase = LiveGamePhase.Reveal;
            }
            else
            {
                OpenQuestion(target, now);
            }

            _lastActivityAt = now;
            return Result.Success();
        }
    }

    public Result Reveal(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_pausedAt is not null)
            {
                return Result.Failure(LiveGameErrors.Paused);
            }

            if (_phase == LiveGamePhase.Decisive)
            {
                _phase = LiveGamePhase.DecisiveReveal;
                _lastActivityAt = now;
                return Result.Success();
            }

            if (_phase != LiveGamePhase.Question)
            {
                return Result.Failure(LiveGameErrors.InvalidPhase);
            }

            RevealCurrent(now);
            return Result.Success();
        }
    }

    public Result ShowScoreboard(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_pausedAt is not null)
            {
                return Result.Failure(LiveGameErrors.Paused);
            }

            if (_phase is not (LiveGamePhase.Reveal or LiveGamePhase.Question or LiveGamePhase.Standings))
            {
                return Result.Failure(LiveGameErrors.InvalidPhase);
            }

            if (_phase == LiveGamePhase.Question)
            {
                RevealCurrent(now);
            }

            _phase = LiveGamePhase.Scoreboard;
            _lastActivityAt = now;
            return Result.Success();
        }
    }

    /// <summary>
    /// "Pausa": freezes the game wherever it is. An open question's answer window, auto-reveal and
    /// speed bonus stop counting (the remaining time is kept), answers are refused, and away time
    /// isn't counted. Pausing while a resume countdown runs cancels the resume.
    /// </summary>
    public Result Pause(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_phase == LiveGamePhase.Finished)
            {
                return Result.Failure(LiveGameErrors.InvalidPhase);
            }

            if (_pausedAt is not null)
            {
                _resumeAt = null;
                _lastActivityAt = now;
                return Result.Success();
            }

            // Close the answer window so the pause doesn't count as time away; Resume opens a new one
            if (_phase == LiveGamePhase.Question)
            {
                CloseQuestionWindow(now);
            }

            _countdownWasRunning = _phase == LiveGamePhase.Ready && _countdownStartedAt is not null;
            _countdownStartedAt = null;
            _pausedAt = now;
            _resumeAt = null;
            _lastActivityAt = now;
            return Result.Success();
        }
    }

    /// <summary>
    /// "Fortsätt". An open question (or a running Ready countdown) continues after a short 3-2-1
    /// (<see cref="ResumeCountdown"/>) so nobody is surprised; other phases continue at once.
    /// </summary>
    public Result Resume(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_pausedAt is null)
            {
                return Result.Success();
            }

            if (_phase == LiveGamePhase.Question || _countdownWasRunning)
            {
                _resumeAt ??= now + ResumeCountdown;
            }
            else
            {
                FinishResume(now);
            }

            _lastActivityAt = now;
            return Result.Success();
        }
    }

    /// <summary>Whether the game is paused (also during the 3-2-1 before it continues).</summary>
    public bool IsPaused
    {
        get
        {
            lock (_lock)
            {
                return _pausedAt is not null;
            }
        }
    }

    // Ends the pause at <paramref name="at"/>: the open question's clock moves forward by the pause
    // length, so remaining time, speed bonus and the client countdown carry on where they stopped.
    private void FinishResume(DateTimeOffset at)
    {
        if (_pausedAt is not { } pausedAt)
        {
            return;
        }

        var paused = at - pausedAt;
        if (_phase == LiveGamePhase.Question && _currentIndex >= 0)
        {
            _questionOpenedAt += paused;
            if (_lastAnswerAt is { } last)
            {
                _lastAnswerAt = last + paused;
            }

            _questionWindows.Add(new QuestionWindow(_currentIndex, at));
        }

        if (_phase == LiveGamePhase.Ready && _countdownWasRunning)
        {
            _countdownStartedAt = at;
        }

        ClearPause();
        _lastActivityAt = at;
    }

    private void ClearPause()
    {
        _pausedAt = null;
        _resumeAt = null;
        _countdownWasRunning = false;
    }

    // Frozen remaining seconds of an open multiple-choice question while paused, else null.
    private int? PausedSecondsLeft() =>
        _pausedAt is { } pausedAt && OpenChoiceQuestionAt() is { } openedAt
            ? Math.Max(0, (int)Math.Ceiling((openedAt + AnswerWindow - pausedAt).TotalSeconds))
            : null;

    /// <summary>
    /// "Kör igen": starts another round on the same game after it has finished, so players, teams,
    /// the join code and a paired TV stay. This round's points move into the evening totals, every
    /// player starts the new round at 0, and the game goes to the Ready screen. Players who are
    /// disconnected right now stay in the game so they can rejoin; the host can remove them.
    /// </summary>
    public Result StartNextRound(LiveGameRound round, DateTimeOffset now)
    {
        if (round.Questions.Count == 0)
        {
            return Result.Failure(LiveGameErrors.NoQuestions);
        }

        lock (_lock)
        {
            if (_phase != LiveGamePhase.Finished)
            {
                return Result.Failure(LiveGameErrors.InvalidPhase);
            }

            var scores = CalculateScores();
            foreach (var (playerId, score) in scores)
            {
                _eveningScores[playerId] = _eveningScores.GetValueOrDefault(playerId) + score;
            }

            foreach (var (team, total) in TeamTotals(scores))
            {
                _teamEveningScores[team] = _teamEveningScores.GetValueOrDefault(team) + total;
            }

            _answers.Clear();
            _revealed.Clear();
            _decisiveAnswers.Clear();
            _teamAdjustments.Clear();
            _questionWindows.Clear();
            foreach (var player in _players.Values)
            {
                player.ScoreAdjustment = 0;
                player.AwayTotal = TimeSpan.Zero;
                player.AwayByQuestion.Clear();
            }

            QuizId = round.QuizId;
            QuizTitle = round.QuizTitle;
            Questions = round.Questions;
            DecisiveQuestion = string.IsNullOrWhiteSpace(round.DecisiveQuestion) ? null : round.DecisiveQuestion.Trim();
            DecisiveAnswer = round.DecisiveAnswer;
            IsPublicQuiz = round.IsPublicQuiz;
            Mode = round.Mode;
            FinalRoundStartIndex = ComputeFinalRoundStart(round.Questions, Extras);

            _currentIndex = -1;
            _lastAnswerAt = null;
            ClearPause();
            _roundNumber++;
            EnterReady(now);
            return Result.Success();
        }
    }

    /// <summary>A player's points from earlier rounds plus this round (equal to the round score in round 1).</summary>
    private int EveningScore(Guid playerId, Dictionary<Guid, int> roundScores) =>
        _eveningScores.GetValueOrDefault(playerId) + roundScores.GetValueOrDefault(playerId);

    public void Finish(DateTimeOffset now)
    {
        lock (_lock)
        {
            ClearPause();
            if (_phase == LiveGamePhase.Question)
            {
                RevealCurrent(now);
            }

            _phase = LiveGamePhase.Finished;
            _lastActivityAt = now;
        }
    }

    public Result AdjustPlayerScore(Guid playerId, int delta, DateTimeOffset now)
    {
        if (delta == 0 || Math.Abs(delta) > MaxScoreAdjustment)
        {
            return Result.Failure(LiveGameErrors.InvalidAdjustment);
        }

        lock (_lock)
        {
            if (!_players.TryGetValue(playerId, out var player))
            {
                return Result.Failure(LiveGameErrors.PlayerNotFound);
            }

            player.ScoreAdjustment += delta;
            _lastActivityAt = now;
            return Result.Success();
        }
    }

    public Result AdjustTeamScore(string? team, int delta, DateTimeOffset now)
    {
        if (delta == 0 || Math.Abs(delta) > MaxScoreAdjustment)
        {
            return Result.Failure(LiveGameErrors.InvalidAdjustment);
        }

        var teamName = Teams.FirstOrDefault(t => string.Equals(t, team, StringComparison.Ordinal));
        if (teamName is null)
        {
            return Result.Failure(LiveGameErrors.InvalidTeam);
        }

        lock (_lock)
        {
            _teamAdjustments[teamName] = _teamAdjustments.GetValueOrDefault(teamName) + delta;
            _lastActivityAt = now;
            return Result.Success();
        }
    }

    // ──────────────────────────────────────────────
    // Player actions
    // ──────────────────────────────────────────────

    public Result SubmitAnswer(Guid playerId, string? artist, string? answer, DateTimeOffset now) =>
        SubmitAnswer(playerId, artist, answer, year: null, now);

    public Result SubmitAnswer(Guid playerId, string? artist, string? answer, int? year, DateTimeOffset now)
    {
        var artistText = Truncate(artist);
        var answerText = Truncate(answer);
        var yearGuess = YearGuessScoring.Normalize(year, now.Year);

        lock (_lock)
        {
            if (_phase != LiveGamePhase.Question || _currentIndex < 0 || _revealed.Contains(_currentIndex))
            {
                return Result.Failure(LiveGameErrors.AnswersClosed);
            }

            if (_pausedAt is not null)
            {
                return Result.Failure(LiveGameErrors.Paused);
            }

            if (!_players.ContainsKey(playerId))
            {
                return Result.Failure(LiveGameErrors.PlayerNotFound);
            }

            var answers = _answers.TryGetValue(_currentIndex, out var existing) ? existing : _answers[_currentIndex] = [];
            if (answers.ContainsKey(playerId))
            {
                return Result.Failure(LiveGameErrors.AlreadyAnswered);
            }

            var question = Questions[_currentIndex];
            if (question.IsMultipleChoice)
            {
                return Result.Failure(LiveGameErrors.InvalidAnswer);
            }

            var artistCorrect = FuzzyMatcher.IsArtistMatch(artistText, question.Artist);
            var answerCorrect = FuzzyMatcher.IsExactMatch(answerText, question.Answer);
            var elapsed = now - _questionOpenedAt;
            var hasYearStep = HasYearStep(_currentIndex);
            if (!hasYearStep)
            {
                yearGuess = null;
            }

            answers[playerId] = new LiveGameAnswer(
                artistText,
                answerText,
                artistCorrect,
                answerCorrect,
                yearGuess,
                CalculatePoints(
                    artistCorrect,
                    answerCorrect,
                    hasYearStep ? YearGuessScoring.Points(yearGuess, question.Year) : 0,
                    elapsed,
                    Extras.SpeedBonus,
                    IsFinalRound(_currentIndex)));
            _lastActivityAt = now;
            return Result.Success();
        }
    }

    /// <summary>Locks in a multiple-choice answer (option 0–3) for the open question. One tap, no changing.</summary>
    public Result SubmitChoice(Guid playerId, int option, DateTimeOffset now)
    {
        if (!MultipleChoiceRules.IsValidChoice(option))
        {
            return Result.Failure(LiveGameErrors.InvalidAnswer);
        }

        lock (_lock)
        {
            if (_phase != LiveGamePhase.Question || _currentIndex < 0 || _revealed.Contains(_currentIndex))
            {
                return Result.Failure(LiveGameErrors.AnswersClosed);
            }

            if (_pausedAt is not null)
            {
                return Result.Failure(LiveGameErrors.Paused);
            }

            if (!_players.ContainsKey(playerId))
            {
                return Result.Failure(LiveGameErrors.PlayerNotFound);
            }

            var question = Questions[_currentIndex];
            if (question.Choice is not { } choice)
            {
                return Result.Failure(LiveGameErrors.InvalidAnswer);
            }

            // Judged by the server's clock: the countdown is over (a little grace for latency)
            if (now > _questionOpenedAt + AnswerWindow + AnswerGrace)
            {
                return Result.Failure(LiveGameErrors.AnswersClosed);
            }

            var answers = _answers.TryGetValue(_currentIndex, out var existing) ? existing : _answers[_currentIndex] = [];
            if (answers.ContainsKey(playerId))
            {
                return Result.Failure(LiveGameErrors.AlreadyAnswered);
            }

            var correct = option == choice.CorrectIndex;
            answers[playerId] = new LiveGameAnswer(
                string.Empty,
                choice.Options[option],
                false,
                correct,
                null,
                CalculateChoicePoints(correct, now - _questionOpenedAt, AnswerWindow, Extras.SpeedBonus, IsFinalRound(_currentIndex)),
                option);
            _lastAnswerAt = now;
            _lastActivityAt = now;
            return Result.Success();
        }
    }

    /// <summary>
    /// The phone hid the page (other tab or app, home screen, locked screen). Best effort: a
    /// suspended page may never send this, which is why disconnects also mark a player away.
    /// </summary>
    public Result ReportPageHidden(Guid playerId, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (!_players.TryGetValue(playerId, out var player))
            {
                return Result.Failure(LiveGameErrors.PlayerNotFound);
            }

            if (TryCountAwayReport(player, now))
            {
                player.AwaySince ??= now;
            }

            return Result.Success();
        }
    }

    /// <summary>
    /// The page is visible again. <paramref name="reportedAwaySeconds"/> is the phone's own
    /// measurement; it is only used when the server never learned that the player left.
    /// </summary>
    public Result ReportPageVisible(Guid playerId, double? reportedAwaySeconds, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (!_players.TryGetValue(playerId, out var player))
            {
                return Result.Failure(LiveGameErrors.PlayerNotFound);
            }

            // Coming back always closes an open away period, even when rate limited,
            // so a player can't get stuck as "away".
            if (TryCountAwayReport(player, now) || player.AwaySince is not null)
            {
                EndAway(player, now, ToReportedAway(reportedAwaySeconds));
            }

            return Result.Success();
        }
    }

    public Result SubmitDecisiveAnswer(Guid playerId, string? answer, DateTimeOffset now)
    {
        var text = Truncate(answer);
        lock (_lock)
        {
            if (_phase != LiveGamePhase.Decisive)
            {
                return Result.Failure(LiveGameErrors.AnswersClosed);
            }

            if (_pausedAt is not null)
            {
                return Result.Failure(LiveGameErrors.Paused);
            }

            if (!_players.ContainsKey(playerId))
            {
                return Result.Failure(LiveGameErrors.PlayerNotFound);
            }

            if (string.IsNullOrEmpty(text) || !_decisiveAnswers.TryAdd(playerId, text))
            {
                return Result.Failure(LiveGameErrors.AlreadyAnswered);
            }

            _lastActivityAt = now;
            return Result.Success();
        }
    }

    // ──────────────────────────────────────────────
    // Views
    // ──────────────────────────────────────────────

    public LiveGameHostView BuildHostView()
    {
        lock (_lock)
        {
            var scores = CalculateScores();
            var movement = BuildMovement(scores);
            var currentAnswers = _currentIndex >= 0 && _answers.TryGetValue(_currentIndex, out var a) ? a : null;
            var showResults = _phase is LiveGamePhase.Reveal or LiveGamePhase.Scoreboard or LiveGamePhase.Standings && currentAnswers is not null;
            var current = CurrentQuestionOrNull();
            var choiceRevealed = current?.Choice is not null && IsCurrentRevealed();

            return new LiveGameHostView
            {
                Code = Code,
                QuizId = QuizId,
                QuizTitle = QuizTitle,
                RoundNumber = _roundNumber,
                ServerNow = DateTimeOffset.UtcNow,
                QuestionOpenedAt = OpenChoiceQuestionAt(),
                AnswerWindowSeconds = AnswerWindow.TotalSeconds,
                Phase = _phase,
                CountdownStarted = _phase == LiveGamePhase.Ready && _countdownStartedAt is not null,
                Paused = _pausedAt is not null,
                PausedAt = _pausedAt,
                ResumeAt = _resumeAt,
                PausedSecondsLeft = PausedSecondsLeft(),
                CurrentIndex = _currentIndex,
                TotalQuestions = Questions.Count,
                HasDecisiveQuestion = DecisiveQuestion is not null,
                TeamMode = TeamMode,
                Extras = Extras,
                FinalRoundStartIndex = FinalRoundStartIndex,
                IsFinalRound = _currentIndex >= 0 && IsFinalRound(_currentIndex),
                HasYearStep = HasYearStep(_currentIndex),
                CorrectYear = _phase is LiveGamePhase.Reveal or LiveGamePhase.Scoreboard or LiveGamePhase.Standings && HasYearStep(_currentIndex)
                    ? Questions[_currentIndex].Year
                    : null,
                Mode = Mode,
                CurrentQuestionId = _currentIndex >= 0 && _currentIndex < Questions.Count ? Questions[_currentIndex].Id : null,
                Prompt = current?.Prompt?.ToString(),
                Options = current?.Choice?.Options,
                CorrectOption = choiceRevealed ? current!.Choice!.CorrectIndex : null,
                OptionCounts = choiceRevealed ? CountChoices(currentAnswers) : null,
                PreviewUrl = current?.PreviewUrl,
                NextPreviewUrl = _currentIndex + 1 < Questions.Count ? Questions[_currentIndex + 1].PreviewUrl : null,
                Teams = BuildTeamScores(scores, movement),
                Players = _players.Values
                    .OrderByDescending(p => scores[p.Id])
                    .ThenBy(p => p.JoinedAt)
                    .Select(p => new LiveGamePlayerSummary
                    {
                        Id = p.Id,
                        Nickname = p.Nickname,
                        Team = p.Team,
                        Score = scores[p.Id],
                        Rank = movement.Ranks[p.Id],
                        PreviousRank = movement.PreviousRanks?[p.Id],
                        LastQuestionPoints = movement.LastPoints.GetValueOrDefault(p.Id),
                        Connected = p.ConnectionId is not null,
                        HasAnswered = _phase == LiveGamePhase.Decisive
                            ? _decisiveAnswers.ContainsKey(p.Id)
                            : currentAnswers?.ContainsKey(p.Id) == true,
                        EveningScore = EveningScore(p.Id, scores),
                        IsAwayNow = p.AwaySince is not null,
                        AwaySecondsTotal = WholeSeconds(p.AwayTotal),
                        AwaySecondsThisQuestion = _currentIndex >= 0
                            ? WholeSeconds(p.AwayByQuestion.GetValueOrDefault(_currentIndex))
                            : 0
                    })
                    .ToList(),
                AnsweredCount = _phase == LiveGamePhase.Decisive ? _decisiveAnswers.Count : currentAnswers?.Count ?? 0,
                Results = showResults
                    ? currentAnswers!
                        .Where(kv => _players.ContainsKey(kv.Key))
                        .Select(kv => new LiveGameAnswerResult
                        {
                            PlayerId = kv.Key,
                            Nickname = _players[kv.Key].Nickname,
                            Artist = kv.Value.Artist,
                            Answer = kv.Value.Answer,
                            ArtistCorrect = kv.Value.ArtistCorrect,
                            AnswerCorrect = kv.Value.AnswerCorrect,
                            Year = kv.Value.Year,
                            Choice = kv.Value.Choice,
                            Points = kv.Value.Points.Total,
                            Breakdown = kv.Value.Points
                        })
                        .OrderByDescending(r => r.Points)
                        .ToList()
                    : [],
                DecisiveAnswers = _phase is LiveGamePhase.DecisiveReveal or LiveGamePhase.Finished
                    ? _decisiveAnswers
                        .Where(kv => _players.ContainsKey(kv.Key))
                        .Select(kv => new LiveGameDecisiveAnswer { Nickname = _players[kv.Key].Nickname, Answer = kv.Value })
                        .ToList()
                    : []
            };
        }
    }

    /// <summary>
    /// The shared game screen for a paired TV. Display-only: no host-only data (time away, keys)
    /// and no correct answers until the current question is revealed.
    /// </summary>
    public LiveGameTvView BuildTvView(DateTimeOffset now)
    {
        lock (_lock)
        {
            var scores = CalculateScores();
            var movement = BuildMovement(scores);
            var currentAnswers = _currentIndex >= 0 && _answers.TryGetValue(_currentIndex, out var a) ? a : null;
            var question = CurrentQuestionOrNull();
            var revealed = question is not null && IsCurrentRevealed();
            var secondsLeft = _phase == LiveGamePhase.Question && question?.IsMultipleChoice == true
                ? Math.Max(0, (int)Math.Ceiling((_questionOpenedAt + AnswerWindow - (_pausedAt ?? now)).TotalSeconds))
                : (int?)null;

            return new LiveGameTvView
            {
                Code = Code,
                QuizTitle = QuizTitle,
                RoundNumber = _roundNumber,
                ServerNow = now,
                QuestionOpenedAt = OpenChoiceQuestionAt(),
                AnswerWindowSeconds = AnswerWindow.TotalSeconds,
                Phase = _phase,
                CountdownStarted = _phase == LiveGamePhase.Ready && _countdownStartedAt is not null,
                Paused = _pausedAt is not null,
                PausedAt = _pausedAt,
                ResumeAt = _resumeAt,
                PausedSecondsLeft = PausedSecondsLeft(),
                CurrentIndex = _currentIndex,
                TotalQuestions = Questions.Count,
                HasDecisiveQuestion = DecisiveQuestion is not null,
                TeamMode = TeamMode,
                Extras = Extras,
                Mode = Mode,
                FinalRoundStartIndex = FinalRoundStartIndex,
                IsFinalRound = _currentIndex >= 0 && IsFinalRound(_currentIndex),
                HasYearStep = question is not null && HasYearStep(_currentIndex),
                CurrentQuestionId = question?.Id,
                SectionTitle = question?.SectionTitle,
                QuestionText = question?.Question,
                Prompt = question?.Prompt?.ToString(),
                Options = question?.Choice?.Options,
                PreviewUrl = question?.PreviewUrl,
                SecondsLeft = secondsLeft,
                CorrectOption = revealed ? question!.Choice?.CorrectIndex : null,
                OptionCounts = revealed && question!.IsMultipleChoice ? CountChoices(currentAnswers) : null,
                CorrectArtist = revealed ? question!.Artist : null,
                CorrectAnswer = revealed ? question!.Answer : null,
                SongTitle = revealed ? question!.SongTitle : null,
                CorrectYear = revealed && HasYearStep(_currentIndex) ? question!.Year : null,
                Results = revealed && currentAnswers is not null
                    ? currentAnswers
                        .Where(kv => _players.ContainsKey(kv.Key))
                        .Select(kv => new LiveGameTvAnswer
                        {
                            PlayerId = kv.Key,
                            Nickname = _players[kv.Key].Nickname,
                            Artist = kv.Value.Artist,
                            Answer = kv.Value.Answer,
                            ArtistCorrect = kv.Value.ArtistCorrect,
                            AnswerCorrect = kv.Value.AnswerCorrect,
                            Year = kv.Value.Year,
                            Choice = kv.Value.Choice,
                            Points = kv.Value.Points.Total,
                            Breakdown = kv.Value.Points
                        })
                        .OrderByDescending(r => r.Points)
                        .ToList()
                    : [],
                AnsweredCount = _phase == LiveGamePhase.Decisive ? _decisiveAnswers.Count : currentAnswers?.Count ?? 0,
                Players = _players.Values
                    .OrderByDescending(p => scores[p.Id])
                    .ThenBy(p => p.JoinedAt)
                    .Select(p => new LiveGameTvPlayer
                    {
                        Id = p.Id,
                        Nickname = p.Nickname,
                        Team = p.Team,
                        Score = scores[p.Id],
                        Rank = movement.Ranks[p.Id],
                        PreviousRank = movement.PreviousRanks?[p.Id],
                        LastQuestionPoints = movement.LastPoints.GetValueOrDefault(p.Id),
                        Connected = p.ConnectionId is not null,
                        HasAnswered = _phase == LiveGamePhase.Decisive
                            ? _decisiveAnswers.ContainsKey(p.Id)
                            : currentAnswers?.ContainsKey(p.Id) == true,
                        EveningScore = EveningScore(p.Id, scores)
                    })
                    .ToList(),
                Teams = BuildTeamScores(scores, movement),
                DecisiveQuestion = _phase is LiveGamePhase.Decisive or LiveGamePhase.DecisiveReveal or LiveGamePhase.Finished
                    ? DecisiveQuestion
                    : null,
                DecisiveAnswer = _phase is LiveGamePhase.DecisiveReveal or LiveGamePhase.Finished ? DecisiveAnswer : null,
                DecisiveAnswers = _phase is LiveGamePhase.DecisiveReveal or LiveGamePhase.Finished
                    ? _decisiveAnswers
                        .Where(kv => _players.ContainsKey(kv.Key))
                        .Select(kv => new LiveGameDecisiveAnswer { Nickname = _players[kv.Key].Nickname, Answer = kv.Value })
                        .ToList()
                    : []
            };
        }
    }

    public LiveGamePlayerView? BuildPlayerView(Guid playerId)
    {
        lock (_lock)
        {
            if (!_players.TryGetValue(playerId, out var player))
            {
                return null;
            }

            var scores = CalculateScores();
            var movement = BuildMovement(scores);
            var ranked = _players.Values
                .OrderByDescending(p => scores[p.Id])
                .ThenBy(p => p.JoinedAt)
                .ToList();
            var myScore = scores[playerId];
            var myRank = movement.Ranks[playerId];
            var eveningScores = _players.Keys.ToDictionary(id => id, id => EveningScore(id, scores));

            // Only the closest player above (by score), never the full standings
            var ahead = ranked
                .Where(p => scores[p.Id] > myScore)
                .OrderBy(p => scores[p.Id])
                .ThenBy(p => p.JoinedAt)
                .FirstOrDefault();

            var inQuestion = _currentIndex >= 0 && _phase is LiveGamePhase.Question or LiveGamePhase.Reveal or LiveGamePhase.Scoreboard or LiveGamePhase.Standings;
            var question = inQuestion ? Questions[_currentIndex] : null;
            var isRevealed = question is not null && _revealed.Contains(_currentIndex) && _phase != LiveGamePhase.Question;
            LiveGameAnswer? myAnswer = null;
            if (question is not null && _answers.TryGetValue(_currentIndex, out var answers))
            {
                answers.TryGetValue(playerId, out myAnswer);
            }

            return new LiveGamePlayerView
            {
                Code = Code,
                QuizTitle = QuizTitle,
                RoundNumber = _roundNumber,
                ServerNow = DateTimeOffset.UtcNow,
                QuestionOpenedAt = OpenChoiceQuestionAt(),
                AnswerWindowSeconds = AnswerWindow.TotalSeconds,
                PublicQuizId = IsPublicQuiz ? QuizId : null,
                PlayerId = playerId,
                Nickname = player.Nickname,
                Team = player.Team,
                Phase = _phase,
                CountdownStarted = _phase == LiveGamePhase.Ready && _countdownStartedAt is not null,
                Paused = _pausedAt is not null,
                PausedAt = _pausedAt,
                ResumeAt = _resumeAt,
                PausedSecondsLeft = PausedSecondsLeft(),
                CurrentIndex = _currentIndex,
                TotalQuestions = Questions.Count,
                SectionTitle = question?.SectionTitle,
                QuestionText = question?.Question,
                Extras = Extras,
                HasYearStep = question is not null && HasYearStep(_currentIndex),
                IsFinalRound = question is not null && IsFinalRound(_currentIndex),
                HasAnswered = _phase == LiveGamePhase.Decisive || _phase == LiveGamePhase.DecisiveReveal
                    ? _decisiveAnswers.ContainsKey(playerId)
                    : myAnswer is not null,
                Mode = Mode,
                Prompt = question?.Prompt?.ToString(),
                Options = question?.Choice?.Options,
                YourChoice = myAnswer?.Choice,
                // Correct answers are only included once the question is revealed.
                Result = isRevealed
                    ? new LiveGamePlayerResult
                    {
                        CorrectArtist = question!.Artist,
                        CorrectAnswer = question.Answer,
                        SongTitle = question.SongTitle,
                        YourArtist = myAnswer?.Artist,
                        YourAnswer = myAnswer?.Answer,
                        ArtistCorrect = myAnswer?.ArtistCorrect ?? false,
                        AnswerCorrect = myAnswer?.AnswerCorrect ?? false,
                        CorrectYear = HasYearStep(_currentIndex) ? question.Year : null,
                        YourYear = myAnswer?.Year,
                        CorrectOption = question.Choice?.CorrectIndex,
                        YourChoice = myAnswer?.Choice,
                        Points = myAnswer?.Points.Total ?? 0,
                        Breakdown = myAnswer?.Points ?? LiveGamePointsBreakdown.Zero
                    }
                    : null,
                Score = myScore,
                Rank = myRank,
                PreviousRank = movement.PreviousRanks?[playerId],
                LastQuestionPoints = movement.LastPoints.GetValueOrDefault(playerId),
                Ahead = ahead is null ? null : new LiveGameAheadEntry { Nickname = ahead.Nickname, Score = scores[ahead.Id] },
                EveningScore = eveningScores[playerId],
                EveningRank = Rank(eveningScores)[playerId],
                PlayerCount = _players.Count,
                Leaderboard = ranked
                    .Take(LeaderboardSize)
                    .Select(p => new LiveGameLeaderboardEntry { Nickname = p.Nickname, Team = p.Team, Score = scores[p.Id], EveningScore = eveningScores[p.Id] })
                    .ToList(),
                Teams = BuildTeamScores(scores, movement),
                DecisiveQuestion = _phase is LiveGamePhase.Decisive or LiveGamePhase.DecisiveReveal or LiveGamePhase.Finished
                    ? DecisiveQuestion
                    : null,
                DecisiveAnswer = _phase is LiveGamePhase.DecisiveReveal or LiveGamePhase.Finished ? DecisiveAnswer : null
            };
        }
    }

    // ──────────────────────────────────────────────
    // Internals (callers hold the lock)
    // ──────────────────────────────────────────────

    /// <summary>
    /// 10 per correct part, year points ×3 (9/6/3), a speed bonus for a correct artist or answer
    /// (+4 in the first third of the window, +2 in the second), and everything doubled in the final round.
    /// </summary>
    internal static LiveGamePointsBreakdown CalculatePoints(
        bool artistCorrect,
        bool answerCorrect,
        int yearPoints,
        TimeSpan elapsed,
        bool speedBonus,
        bool finalRound)
    {
        var anyCorrect = artistCorrect || answerCorrect;
        var speed = 0;
        if (speedBonus && anyCorrect)
        {
            var third = SpeedBonusWindow / 3;
            speed = elapsed <= third ? FastBonus : elapsed <= third * 2 ? QuickBonus : 0;
        }

        return new LiveGamePointsBreakdown
        {
            Artist = artistCorrect ? PointsPerCorrectPart : 0,
            Answer = answerCorrect ? PointsPerCorrectPart : 0,
            Year = yearPoints * YearPointsScale,
            Speed = speed,
            Multiplier = finalRound ? 2 : 1
        };
    }

    /// <summary>
    /// Multiple choice: 10 for the right option, plus a speed bonus from 10 (instant) down to 0 at
    /// the end of <paramref name="window"/> (20 s for trivia, 30 s for party), and everything
    /// doubled in the final round.
    /// </summary>
    internal static LiveGamePointsBreakdown CalculateChoicePoints(bool correct, TimeSpan elapsed, TimeSpan window, bool speedBonus, bool finalRound)
    {
        var speed = 0;
        if (correct && speedBonus)
        {
            var remaining = 1 - Math.Clamp(elapsed / window, 0, 1);
            speed = (int)Math.Round(MaxChoiceSpeedBonus * remaining, MidpointRounding.AwayFromZero);
        }

        return new LiveGamePointsBreakdown
        {
            Answer = correct ? PointsPerCorrectPart : 0,
            Speed = speed,
            Multiplier = finalRound ? 2 : 1
        };
    }

    private LiveGameQuestion? CurrentQuestionOrNull() =>
        _currentIndex >= 0 && _currentIndex < Questions.Count
        && _phase is LiveGamePhase.Question or LiveGamePhase.Reveal or LiveGamePhase.Scoreboard or LiveGamePhase.Standings
            ? Questions[_currentIndex]
            : null;

    private bool IsCurrentRevealed() =>
        _currentIndex >= 0 && _revealed.Contains(_currentIndex) && _phase != LiveGamePhase.Question;

    private static int[] CountChoices(Dictionary<Guid, LiveGameAnswer>? answers)
    {
        var counts = new int[MultipleChoiceRules.OptionCount];
        if (answers is null)
        {
            return counts;
        }

        foreach (var answer in answers.Values)
        {
            if (answer.Choice is { } choice && MultipleChoiceRules.IsValidChoice(choice))
            {
                counts[choice]++;
            }
        }

        return counts;
    }

    private static int? IndexOfFirst(IReadOnlyList<LiveGameQuestion> questions, int sectionIndex)
    {
        for (var i = 0; i < questions.Count; i++)
        {
            if (questions[i].SectionIndex == sectionIndex)
            {
                return i;
            }
        }

        return null;
    }

    private void EnterReady(DateTimeOffset now)
    {
        _phase = LiveGamePhase.Ready;
        _countdownStartedAt = null;
        _lastActivityAt = now;
    }

    private void OpenFirstQuestionCore(DateTimeOffset now)
    {
        _countdownStartedAt = null;
        GoForwardFrom(-1, now);
    }

    private void GoForwardFrom(int index, DateTimeOffset now)
    {
        var next = index + 1;
        if (next < Questions.Count)
        {
            _currentIndex = next;
            if (_revealed.Contains(next))
            {
                _phase = LiveGamePhase.Reveal;
            }
            else
            {
                OpenQuestion(next, now);
            }
        }
        else if (DecisiveQuestion is not null)
        {
            _phase = LiveGamePhase.Decisive;
        }
        else
        {
            _phase = LiveGamePhase.Finished;
        }

        _lastActivityAt = now;
    }

    private void OpenQuestion(int index, DateTimeOffset now)
    {
        CloseQuestionWindow(now);
        _currentIndex = index;
        _phase = LiveGamePhase.Question;
        _questionOpenedAt = now;
        _lastAnswerAt = null;
        _questionWindows.Add(new QuestionWindow(index, now));
    }

    private void RevealCurrent(DateTimeOffset now)
    {
        CloseQuestionWindow(now);
        _revealed.Add(_currentIndex);
        _phase = LiveGamePhase.Reveal;
        _lastActivityAt = now;
    }

    /// <summary>
    /// Ends the open answer window. Players who are still away get the time so far counted now,
    /// so the reveal and the final summary include it; their away period goes on from here.
    /// </summary>
    private void CloseQuestionWindow(DateTimeOffset now)
    {
        if (_questionWindows.Count == 0 || _questionWindows[^1].End is not null)
        {
            return;
        }

        foreach (var player in _players.Values)
        {
            if (player.AwaySince is { } since)
            {
                AddAway(player, since, now);
                player.AwaySince = now;
            }
        }

        _questionWindows[^1] = _questionWindows[^1] with { End = now };
    }

    /// <summary>Closes the player's away period. Without a known start, the phone's own measurement is used.</summary>
    private void EndAway(LiveGamePlayer player, DateTimeOffset now, TimeSpan? reportedAway)
    {
        if (player.AwaySince is { } since)
        {
            AddAway(player, since, now);
            player.AwaySince = null;
            player.LastAwayEndedAt = now;
            return;
        }

        if (reportedAway is { } duration && duration > TimeSpan.Zero)
        {
            // Never count time again that an earlier away period (e.g. a disconnect) already covered
            var from = now - duration;
            if (player.LastAwayEndedAt is { } lastEnd && lastEnd > from)
            {
                from = lastEnd;
            }

            AddAway(player, from, now);
            player.LastAwayEndedAt = now;
        }
    }

    /// <summary>Adds the part of [from, to] that falls inside open answer windows.</summary>
    private void AddAway(LiveGamePlayer player, DateTimeOffset from, DateTimeOffset to)
    {
        if (to <= from)
        {
            return;
        }

        foreach (var window in _questionWindows)
        {
            var start = from > window.Start ? from : window.Start;
            var end = window.End is { } windowEnd && windowEnd < to ? windowEnd : to;
            if (end <= start)
            {
                continue;
            }

            var overlap = end - start;
            player.AwayTotal += overlap;
            player.AwayByQuestion[window.Index] = player.AwayByQuestion.GetValueOrDefault(window.Index) + overlap;
        }
    }

    private static bool TryCountAwayReport(LiveGamePlayer player, DateTimeOffset now)
    {
        if (now - player.AwayReportWindowStart >= AwayReportWindow)
        {
            player.AwayReportWindowStart = now;
            player.AwayReportsInWindow = 0;
        }

        if (player.AwayReportsInWindow >= MaxAwayReportsPerWindow)
        {
            return false;
        }

        player.AwayReportsInWindow++;
        return true;
    }

    private static TimeSpan? ToReportedAway(double? seconds) =>
        seconds is { } value && double.IsFinite(value) && value > 0
            ? TimeSpan.FromSeconds(Math.Min(value, MaxReportedAway.TotalSeconds))
            : null;

    private static int WholeSeconds(TimeSpan value) => (int)Math.Round(value.TotalSeconds, MidpointRounding.AwayFromZero);

    /// <summary>The question whose points were just added: the current one once revealed, else null.</summary>
    private int? LastRevealedIndex =>
        _currentIndex >= 0
        && _revealed.Contains(_currentIndex)
        && _phase is LiveGamePhase.Reveal or LiveGamePhase.Scoreboard or LiveGamePhase.Standings
            ? _currentIndex
            : null;

    /// <summary>
    /// Ranks now and before the last revealed question, plus each player's points from it, so the
    /// leaderboard can show "+24" and "▲2" without the clients guessing.
    /// </summary>
    private RankMovement BuildMovement(Dictionary<Guid, int> scores)
    {
        var ranks = Rank(scores);
        if (LastRevealedIndex is not { } index)
        {
            return new RankMovement(ranks, null, [], null);
        }

        var before = CalculateScores(excludeIndex: index);
        var lastPoints = _answers.TryGetValue(index, out var answers)
            ? answers.Where(kv => _players.ContainsKey(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value.Points.Total)
            : [];
        return new RankMovement(ranks, Rank(before), lastPoints, before);
    }

    /// <summary>Competition ranking: equal scores share a place (1, 2, 2, 4).</summary>
    internal static Dictionary<Guid, int> Rank(IReadOnlyDictionary<Guid, int> scores) =>
        scores.ToDictionary(kv => kv.Key, kv => 1 + scores.Values.Count(other => other > kv.Value));

    private Dictionary<Guid, int> CalculateScores(int? excludeIndex = null)
    {
        var scores = _players.Values.ToDictionary(p => p.Id, p => p.ScoreAdjustment);
        foreach (var (index, answers) in _answers)
        {
            // Points only count once the question is revealed, so the scoreboard can't leak
            // who answered correctly while the question is still open.
            if (!_revealed.Contains(index) || index == excludeIndex)
            {
                continue;
            }

            foreach (var (playerId, answer) in answers)
            {
                if (scores.ContainsKey(playerId))
                {
                    scores[playerId] += answer.Points.Total;
                }
            }
        }

        return scores;
    }

    private List<LiveGameTeamScore> BuildTeamScores(Dictionary<Guid, int> scores, RankMovement movement)
    {
        var now = TeamTotals(scores);
        var before = movement.ScoresBefore is null ? null : TeamTotals(movement.ScoresBefore);
        var ranks = RankTeams(now);
        var previousRanks = before is null ? null : RankTeams(before);

        return Teams
            .Select(team => new LiveGameTeamScore
            {
                Name = team,
                Score = now[team],
                PlayerCount = _players.Values.Count(p => p.Team == team),
                Rank = ranks[team],
                PreviousRank = previousRanks?[team],
                LastQuestionPoints = before is null ? 0 : now[team] - before[team],
                EveningScore = _teamEveningScores.GetValueOrDefault(team) + now[team]
            })
            .OrderByDescending(t => t.Score)
            .ToList();
    }

    private Dictionary<string, int> TeamTotals(Dictionary<Guid, int> scores) =>
        Teams.ToDictionary(
            team => team,
            team => _players.Values.Where(p => p.Team == team).Sum(p => scores[p.Id]) + _teamAdjustments.GetValueOrDefault(team),
            StringComparer.Ordinal);

    private static Dictionary<string, int> RankTeams(Dictionary<string, int> totals) =>
        totals.ToDictionary(kv => kv.Key, kv => 1 + totals.Values.Count(other => other > kv.Value), StringComparer.Ordinal);

    private static string Truncate(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        return trimmed.Length > MaxAnswerLength ? trimmed[..MaxAnswerLength] : trimmed;
    }

    private static string CreateSecret() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
}

public sealed class LiveGamePlayer(Guid id, string key, string nickname, string? team, DateTimeOffset joinedAt)
{
    public Guid Id { get; } = id;
    public string Key { get; } = key;
    public string Nickname { get; } = nickname;
    public string? Team { get; } = team;
    public DateTimeOffset JoinedAt { get; } = joinedAt;
    public string? ConnectionId { get; internal set; }
    public int ScoreAdjustment { get; internal set; }

    // Time away from the game page while questions were open. Shown to the host only.
    internal DateTimeOffset? AwaySince { get; set; }
    internal DateTimeOffset? LastAwayEndedAt { get; set; }
    internal TimeSpan AwayTotal { get; set; }
    internal Dictionary<int, TimeSpan> AwayByQuestion { get; } = [];
    internal DateTimeOffset AwayReportWindowStart { get; set; }
    internal int AwayReportsInWindow { get; set; }
}

/// <param name="ScoresBefore">Scores without the last revealed question, or null when there is none.</param>
internal sealed record RankMovement(
    Dictionary<Guid, int> Ranks,
    Dictionary<Guid, int>? PreviousRanks,
    Dictionary<Guid, int> LastPoints,
    Dictionary<Guid, int>? ScoresBefore);

/// <summary>When one question was open for answers. <see cref="End"/> is null while it still is.</summary>
internal sealed record QuestionWindow(int Index, DateTimeOffset Start, DateTimeOffset? End = null);

internal sealed record LiveGameAnswer(
    string Artist,
    string Answer,
    bool ArtistCorrect,
    bool AnswerCorrect,
    int? Year,
    LiveGamePointsBreakdown Points,
    int? Choice = null);

/// <summary>What one round plays: the quiz and its questions (see <see cref="LiveGame.StartNextRound"/>).</summary>
public sealed record LiveGameRound(
    Guid QuizId,
    string QuizTitle,
    IReadOnlyList<LiveGameQuestion> Questions,
    string? DecisiveQuestion,
    string? DecisiveAnswer,
    bool IsPublicQuiz,
    LiveGameMode Mode);
