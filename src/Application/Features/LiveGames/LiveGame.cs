using System.Security.Cryptography;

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
    Finished = 6
}

/// <summary>One quiz question flattened out of its section, in play order.</summary>
/// <param name="SectionIndex">Zero-based position of the question's section (round).</param>
/// <param name="Year">The song's checked original release year, or null when the song has no year step.</param>
public sealed record LiveGameQuestion(
    Guid Id,
    string SectionTitle,
    string Question,
    string Answer,
    string? Artist,
    string? SongTitle,
    int SectionIndex = 0,
    int? Year = null);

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

    private const int LeaderboardSize = 5;

    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, LiveGamePlayer> _players = [];
    private readonly HashSet<Guid> _kickedPlayerIds = [];
    private readonly Dictionary<int, Dictionary<Guid, LiveGameAnswer>> _answers = [];
    private readonly HashSet<int> _revealed = [];
    private readonly Dictionary<Guid, string> _decisiveAnswers = [];
    private readonly Dictionary<string, int> _teamAdjustments = new(StringComparer.Ordinal);

    private DateTimeOffset _questionOpenedAt;
    private DateTimeOffset _lastActivityAt;
    private LiveGamePhase _phase = LiveGamePhase.Lobby;
    private int _currentIndex = -1;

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
        LiveGameExtras? extras = null)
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
        Extras = extras ?? LiveGameExtras.All;
        var roundCount = questions.Count == 0 ? 0 : questions.Max(q => q.SectionIndex) + 1;
        FinalRoundStartIndex = Extras.DoubleFinal && roundCount >= 2
            ? IndexOfFirst(questions, roundCount - 1)
            : null;
        CreatedAt = now;
        _lastActivityAt = now;
    }

    public string Code { get; }
    public Guid QuizId { get; }
    public string QuizTitle { get; }
    public Guid HostUserId { get; }

    /// <summary>Secret the host's browser presents to control the game over the hub.</summary>
    public string HostKey { get; }

    public IReadOnlyList<LiveGameQuestion> Questions { get; }
    public string? DecisiveQuestion { get; }
    public string? DecisiveAnswer { get; }
    public IReadOnlyList<string> Teams { get; }
    public bool TeamMode => Teams.Count > 0;

    /// <summary>Whether the quiz is published, so players may be linked to its public page.</summary>
    public bool IsPublicQuiz { get; }

    public LiveGameExtras Extras { get; }

    /// <summary>Index of the first question of the double-points final round, or null when there is none.</summary>
    public int? FinalRoundStartIndex { get; }

    public bool IsFinalRound(int index) => FinalRoundStartIndex is { } start && index >= start;

    /// <summary>Whether players are asked for the year of this question's song.</summary>
    public bool HasYearStep(int index) =>
        Extras.GuessYear && index >= 0 && index < Questions.Count && Questions[index].Year is not null;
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
        if (name.Length == 0 || name.Length > MaxNicknameLength)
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
                _lastActivityAt = now;
            }
        }
    }

    /// <summary>Marks a player disconnected, but only if this connection is still the current one.</summary>
    public bool DisconnectPlayer(Guid playerId, string connectionId)
    {
        lock (_lock)
        {
            if (_players.TryGetValue(playerId, out var player) && player.ConnectionId == connectionId)
            {
                player.ConnectionId = null;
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

            GoForwardFrom(-1, now);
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
            switch (_phase)
            {
                case LiveGamePhase.Lobby:
                    GoForwardFrom(-1, now);
                    break;
                case LiveGamePhase.Question:
                    RevealCurrent(now);
                    break;
                case LiveGamePhase.Reveal:
                case LiveGamePhase.Scoreboard:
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

    /// <summary>Goes back one question. Earlier questions are always shown revealed (no re-answering).</summary>
    public Result Previous(DateTimeOffset now)
    {
        lock (_lock)
        {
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
            if (_phase is not (LiveGamePhase.Reveal or LiveGamePhase.Question))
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

    public void Finish(DateTimeOffset now)
    {
        lock (_lock)
        {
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

    public Result SubmitDecisiveAnswer(Guid playerId, string? answer, DateTimeOffset now)
    {
        var text = Truncate(answer);
        lock (_lock)
        {
            if (_phase != LiveGamePhase.Decisive)
            {
                return Result.Failure(LiveGameErrors.AnswersClosed);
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
            var currentAnswers = _currentIndex >= 0 && _answers.TryGetValue(_currentIndex, out var a) ? a : null;
            var showResults = _phase is LiveGamePhase.Reveal or LiveGamePhase.Scoreboard && currentAnswers is not null;

            return new LiveGameHostView
            {
                Code = Code,
                QuizId = QuizId,
                Phase = _phase,
                CurrentIndex = _currentIndex,
                TotalQuestions = Questions.Count,
                HasDecisiveQuestion = DecisiveQuestion is not null,
                TeamMode = TeamMode,
                Extras = Extras,
                FinalRoundStartIndex = FinalRoundStartIndex,
                IsFinalRound = _currentIndex >= 0 && IsFinalRound(_currentIndex),
                HasYearStep = HasYearStep(_currentIndex),
                CorrectYear = _phase is LiveGamePhase.Reveal or LiveGamePhase.Scoreboard && HasYearStep(_currentIndex)
                    ? Questions[_currentIndex].Year
                    : null,
                Teams = BuildTeamScores(scores),
                Players = _players.Values
                    .OrderByDescending(p => scores[p.Id])
                    .ThenBy(p => p.JoinedAt)
                    .Select(p => new LiveGamePlayerSummary
                    {
                        Id = p.Id,
                        Nickname = p.Nickname,
                        Team = p.Team,
                        Score = scores[p.Id],
                        Connected = p.ConnectionId is not null,
                        HasAnswered = _phase == LiveGamePhase.Decisive
                            ? _decisiveAnswers.ContainsKey(p.Id)
                            : currentAnswers?.ContainsKey(p.Id) == true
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

    public LiveGamePlayerView? BuildPlayerView(Guid playerId)
    {
        lock (_lock)
        {
            if (!_players.TryGetValue(playerId, out var player))
            {
                return null;
            }

            var scores = CalculateScores();
            var ranked = _players.Values
                .OrderByDescending(p => scores[p.Id])
                .ThenBy(p => p.JoinedAt)
                .ToList();
            var myScore = scores[playerId];
            var myRank = 1 + ranked.Count(p => scores[p.Id] > myScore);

            var inQuestion = _currentIndex >= 0 && _phase is LiveGamePhase.Question or LiveGamePhase.Reveal or LiveGamePhase.Scoreboard;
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
                PublicQuizId = IsPublicQuiz ? QuizId : null,
                PlayerId = playerId,
                Nickname = player.Nickname,
                Team = player.Team,
                Phase = _phase,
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
                        Points = myAnswer?.Points.Total ?? 0,
                        Breakdown = myAnswer?.Points ?? LiveGamePointsBreakdown.Zero
                    }
                    : null,
                Score = myScore,
                Rank = myRank,
                PlayerCount = _players.Count,
                Leaderboard = ranked
                    .Take(LeaderboardSize)
                    .Select(p => new LiveGameLeaderboardEntry { Nickname = p.Nickname, Team = p.Team, Score = scores[p.Id] })
                    .ToList(),
                Teams = BuildTeamScores(scores),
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
        _currentIndex = index;
        _phase = LiveGamePhase.Question;
        _questionOpenedAt = now;
    }

    private void RevealCurrent(DateTimeOffset now)
    {
        _revealed.Add(_currentIndex);
        _phase = LiveGamePhase.Reveal;
        _lastActivityAt = now;
    }

    private Dictionary<Guid, int> CalculateScores()
    {
        var scores = _players.Values.ToDictionary(p => p.Id, p => p.ScoreAdjustment);
        foreach (var (index, answers) in _answers)
        {
            // Points only count once the question is revealed, so the scoreboard can't leak
            // who answered correctly while the question is still open.
            if (!_revealed.Contains(index))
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

    private List<LiveGameTeamScore> BuildTeamScores(Dictionary<Guid, int> scores) =>
        Teams
            .Select(team => new LiveGameTeamScore
            {
                Name = team,
                Score = _players.Values.Where(p => p.Team == team).Sum(p => scores[p.Id])
                    + _teamAdjustments.GetValueOrDefault(team),
                PlayerCount = _players.Values.Count(p => p.Team == team)
            })
            .OrderByDescending(t => t.Score)
            .ToList();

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
}

internal sealed record LiveGameAnswer(
    string Artist,
    string Answer,
    bool ArtistCorrect,
    bool AnswerCorrect,
    int? Year,
    LiveGamePointsBreakdown Points);
