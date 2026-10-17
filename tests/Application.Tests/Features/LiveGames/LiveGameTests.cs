using System.Text.Json;

using Application.Features.LiveGames;

using FluentAssertions;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.LiveGames;

public sealed class LiveGameTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 13, 20, 0, 0, TimeSpan.Zero);

    private static readonly LiveGameQuestion[] TwoQuestions =
    [
        new(Guid.NewGuid(), "Section A", "Which year was this released?", "1985", "The Cure", "Close to Me"),
        new(Guid.NewGuid(), "Section A", "What city is mentioned?", "Paris", "ABBA", "Waterloo")
    ];

    private static LiveGame CreateGame(
        IReadOnlyList<LiveGameQuestion>? questions = null,
        string? decisiveQuestion = null,
        IReadOnlyList<string>? teams = null) =>
        new("ABC234", Guid.NewGuid(), "Quiz", Guid.NewGuid(), questions ?? TwoQuestions,
            decisiveQuestion, decisiveQuestion is null ? null : "42", teams ?? [], T0);

    private static LiveGamePlayer Join(LiveGame game, string nickname, string? team = null) =>
        game.AddPlayer(nickname, team, T0).Value;

    // ──────────────────────────────────────────────
    // Joining
    // ──────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ThisNicknameIsWayTooLong")]
    [InlineData("negern")]
    [InlineData("Anna\u202Etxt")]
    [InlineData("A\u200Bnna")]
    [InlineData("Anna\u0007")]
    public void AddPlayer_InvalidNickname_Fails(string nickname)
    {
        var result = CreateGame().AddPlayer(nickname, null, T0);

        result.ApplicationError.Should().Be(LiveGameErrors.InvalidNickname);
    }

    [Theory]
    [InlineData("Anna 🎉")]
    [InlineData("Fan va bra")]
    [InlineData("👨\u200D👩\u200D👧")]
    [InlineData("Åsa-Öberg")]
    public void AddPlayer_ValidNickname_Succeeds(string nickname)
    {
        CreateGame().AddPlayer(nickname, null, T0).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void AddPlayer_DuplicateNicknameIgnoringCase_Fails()
    {
        var game = CreateGame();
        Join(game, "Anna");

        game.AddPlayer("  anna ", null, T0).ApplicationError.Should().Be(LiveGameErrors.NicknameTaken);
    }

    [Fact]
    public void AddPlayer_TeamMode_RequiresExistingTeam()
    {
        var game = CreateGame(teams: ["Red", "Blue"]);

        game.AddPlayer("Anna", null, T0).ApplicationError.Should().Be(LiveGameErrors.InvalidTeam);
        game.AddPlayer("Anna", "Green", T0).ApplicationError.Should().Be(LiveGameErrors.InvalidTeam);
        game.AddPlayer("Anna", "red", T0).Value.Team.Should().Be("Red");
    }

    [Fact]
    public void AddPlayer_WhenFull_Fails()
    {
        var game = CreateGame();
        for (var i = 0; i < LiveGame.MaxPlayers; i++)
        {
            Join(game, $"P{i}");
        }

        game.AddPlayer("Late", null, T0).ApplicationError.Should().Be(LiveGameErrors.GameFull);
    }

    [Fact]
    public void AddPlayer_AfterFinish_Fails()
    {
        var game = CreateGame();
        game.Finish(T0);

        game.AddPlayer("Anna", null, T0).ApplicationError.Should().Be(LiveGameErrors.GameFinished);
    }

    [Fact]
    public void FindPlayer_RequiresMatchingKey()
    {
        var game = CreateGame();
        var player = Join(game, "Anna");

        game.FindPlayer(player.Id, player.Key).Should().BeSameAs(player);
        game.FindPlayer(player.Id, "wrong").Should().BeNull();
        game.FindPlayer(player.Id, null).Should().BeNull();
    }

    [Fact]
    public void IsHostKey_OnlyAcceptsTheGeneratedKey()
    {
        var game = CreateGame();

        game.IsHostKey(game.HostKey).Should().BeTrue();
        game.IsHostKey("nope").Should().BeFalse();
        game.IsHostKey(null).Should().BeFalse();
    }

    // ──────────────────────────────────────────────
    // Flow
    // ──────────────────────────────────────────────

    [Fact]
    public void Flow_WithDecisiveQuestion_GoesThroughAllPhases()
    {
        var game = CreateGame(decisiveQuestion: "How many?");

        game.Start(T0).IsSuccess.Should().BeTrue();
        game.Next(T0);
        game.Next(T0);
        (game.Phase, game.CurrentIndex).Should().Be((LiveGamePhase.Question, 0));

        game.Next(T0);
        game.Phase.Should().Be(LiveGamePhase.Reveal, "next on an open question reveals it first");

        game.Next(T0);
        game.Phase.Should().Be(LiveGamePhase.Standings, "a short leaderboard comes before the next question");

        game.Next(T0);
        (game.Phase, game.CurrentIndex).Should().Be((LiveGamePhase.Question, 1));

        game.Reveal(T0);
        game.Next(T0);
        game.Phase.Should().Be(LiveGamePhase.Decisive);

        game.Next(T0);
        game.Phase.Should().Be(LiveGamePhase.DecisiveReveal);

        game.Next(T0);
        game.Phase.Should().Be(LiveGamePhase.Finished);
    }

    [Fact]
    public void Flow_WithoutDecisiveQuestion_FinishesAfterLastQuestion()
    {
        var game = CreateGame();
        game.StartPlaying(T0);
        game.Next(T0);
        game.Next(T0); // standings
        game.Next(T0);
        game.Next(T0);
        game.Next(T0);

        game.Phase.Should().Be(LiveGamePhase.Finished);
    }

    [Fact]
    public void Start_TwiceFails()
    {
        var game = CreateGame();
        game.StartPlaying(T0);

        game.Start(T0).ApplicationError.Should().Be(LiveGameErrors.InvalidPhase);
    }

    [Fact]
    public void Previous_ShowsEarlierQuestionRevealed_AndNextReturns()
    {
        var game = CreateGame(decisiveQuestion: "How many?");
        game.StartPlaying(T0);
        game.Next(T0);
        game.Next(T0); // standings
        game.Next(T0); // question 2 open

        game.Previous(T0).IsSuccess.Should().BeTrue();
        (game.Phase, game.CurrentIndex).Should().Be((LiveGamePhase.Reveal, 0));

        game.Next(T0);
        game.Phase.Should().Be(LiveGamePhase.Standings);
        game.Next(T0);
        (game.Phase, game.CurrentIndex).Should().Be((LiveGamePhase.Question, 1), "question 2 was never revealed");

        game.Next(T0);
        game.Next(T0); // decisive
        game.Previous(T0);
        (game.Phase, game.CurrentIndex).Should().Be((LiveGamePhase.Reveal, 1));
    }

    [Fact]
    public void Previous_OnFirstQuestion_Fails()
    {
        var game = CreateGame();
        game.StartPlaying(T0);

        game.Previous(T0).ApplicationError.Should().Be(LiveGameErrors.InvalidPhase);
    }

    [Fact]
    public void ShowScoreboard_RevealsOpenQuestion()
    {
        var game = CreateGame();
        var player = Join(game, "Anna");
        game.StartPlaying(T0);
        game.SubmitAnswer(player.Id, "The Cure", "1985", T0);

        game.ShowScoreboard(T0).IsSuccess.Should().BeTrue();

        game.Phase.Should().Be(LiveGamePhase.Scoreboard);
        game.BuildPlayerView(player.Id)!.Score.Should().BeGreaterThan(0);
    }

    // ──────────────────────────────────────────────
    // Answers and scoring
    // ──────────────────────────────────────────────

    [Fact]
    public void SubmitAnswer_ScoresServerSideWithSpeedBonus()
    {
        var game = CreateGame();
        var fast = Join(game, "Fast");
        var slow = Join(game, "Slow");
        var wrong = Join(game, "Wrong");
        game.StartPlaying(T0);

        game.SubmitAnswer(fast.Id, "cure", "1985", T0).IsSuccess.Should().BeTrue();
        game.SubmitAnswer(slow.Id, "The Cure", " 1985 ", T0.AddSeconds(45)).IsSuccess.Should().BeTrue();
        game.SubmitAnswer(wrong.Id, "Depeche Mode", "1990", T0.AddSeconds(1)).IsSuccess.Should().BeTrue();
        game.Reveal(T0.AddMinutes(1));

        var results = game.BuildHostView().Results.ToDictionary(r => r.Nickname);
        results["Fast"].Points.Should().Be(24, "two correct parts plus the top speed bonus");
        results["Slow"].Points.Should().Be(20, "no speed bonus after the bonus window");
        results["Wrong"].Points.Should().Be(0, "no speed bonus without a correct part");
        results["Fast"].ArtistCorrect.Should().BeTrue("artist matching is fuzzy and ignores a leading 'the'");
    }

    [Fact]
    public void SubmitAnswer_OnlyOncePerQuestion()
    {
        var game = CreateGame();
        var player = Join(game, "Anna");
        game.StartPlaying(T0);
        game.SubmitAnswer(player.Id, "x", "y", T0);

        game.SubmitAnswer(player.Id, "The Cure", "1985", T0).ApplicationError.Should().Be(LiveGameErrors.AlreadyAnswered);
    }

    [Fact]
    public void SubmitAnswer_ClosedOutsideOpenQuestion()
    {
        var game = CreateGame();
        var player = Join(game, "Anna");

        game.SubmitAnswer(player.Id, "a", "b", T0).ApplicationError.Should().Be(LiveGameErrors.AnswersClosed);

        game.StartPlaying(T0);
        game.Reveal(T0);
        game.SubmitAnswer(player.Id, "a", "b", T0).ApplicationError.Should().Be(LiveGameErrors.AnswersClosed);
    }

    [Fact]
    public void SubmitAnswer_TruncatesLongInput()
    {
        var game = CreateGame();
        var player = Join(game, "Anna");
        game.StartPlaying(T0);

        game.SubmitAnswer(player.Id, new string('a', 5000), null, T0).IsSuccess.Should().BeTrue();
        game.Reveal(T0);

        game.BuildHostView().Results.Single().Artist.Length.Should().Be(LiveGame.MaxAnswerLength);
    }

    [Theory]
    [InlineData(true, true, 0, 24)]
    [InlineData(true, false, 10, 14)]
    [InlineData(false, true, 15, 12)]
    [InlineData(true, true, 20, 22)]
    [InlineData(true, true, 21, 20)]
    [InlineData(false, false, 0, 0)]
    public void CalculatePoints_SpeedBonusTiers(bool artist, bool answer, int seconds, int expected)
    {
        LiveGame.CalculatePoints(artist, answer, 0, TimeSpan.FromSeconds(seconds), speedBonus: true, finalRound: false)
            .Total.Should().Be(expected);
    }

    [Fact]
    public void CalculatePoints_NoSpeedBonusWhenTurnedOff()
    {
        LiveGame.CalculatePoints(true, true, 0, TimeSpan.Zero, speedBonus: false, finalRound: false)
            .Total.Should().Be(20);
    }

    [Fact]
    public void CalculatePoints_YearPointsAreScaledAndDoNotEarnSpeedBonus()
    {
        var points = LiveGame.CalculatePoints(false, false, 3, TimeSpan.Zero, speedBonus: true, finalRound: false);

        points.Year.Should().Be(9);
        points.Speed.Should().Be(0, "the speed bonus needs a correct artist or answer");
        points.Total.Should().Be(9);
    }

    [Fact]
    public void CalculatePoints_FinalRoundDoublesEverything()
    {
        var points = LiveGame.CalculatePoints(true, true, 2, TimeSpan.Zero, speedBonus: true, finalRound: true);

        points.Multiplier.Should().Be(2);
        points.Total.Should().Be((10 + 10 + 6 + 4) * 2);
    }

    // ──────────────────────────────────────────────
    // Extras: year guess and double-points final
    // ──────────────────────────────────────────────

    private static readonly LiveGameQuestion[] TwoRounds =
    [
        new(Guid.NewGuid(), "Round 1", "Q1", "a1", "The Cure", "Close to Me", 0, 1985),
        new(Guid.NewGuid(), "Round 1", "Q2", "a2", "ABBA", "Waterloo", 0, null),
        new(Guid.NewGuid(), "Final", "Q3", "a3", "Robyn", "Dancing On My Own", 1, 2010)
    ];

    private static LiveGame CreateGameWithExtras(LiveGameExtras extras, IReadOnlyList<LiveGameQuestion>? questions = null) =>
        new("ABC234", Guid.NewGuid(), "Quiz", Guid.NewGuid(), questions ?? TwoRounds, null, null, [], T0, extras: extras);

    [Fact]
    public void YearStep_OnlyForSongsWithACheckedYear()
    {
        var game = CreateGameWithExtras(LiveGameExtras.All);
        var player = Join(game, "Anna");
        game.StartPlaying(T0);

        game.BuildPlayerView(player.Id)!.HasYearStep.Should().BeTrue();
        game.Reveal(T0);
        game.Next(T0); // standings
        game.Next(T0);
        game.BuildPlayerView(player.Id)!.HasYearStep.Should().BeFalse("the second song has no checked year");
    }

    [Theory]
    [InlineData(1985, 9)]
    [InlineData(1987, 6)]
    [InlineData(1980, 3)]
    [InlineData(1979, 0)]
    [InlineData(1500, 0)]
    public void SubmitAnswer_YearGuessScoresByDistance(int guess, int expectedYearPoints)
    {
        var game = CreateGameWithExtras(LiveGameExtras.All with { SpeedBonus = false });
        var player = Join(game, "Anna");
        game.StartPlaying(T0);

        game.SubmitAnswer(player.Id, "nope", "nope", guess, T0).IsSuccess.Should().BeTrue();
        game.Reveal(T0);

        var result = game.BuildPlayerView(player.Id)!.Result!;
        result.Breakdown.Year.Should().Be(expectedYearPoints);
        result.CorrectYear.Should().Be(1985);
        game.BuildHostView().CorrectYear.Should().Be(1985);
    }

    [Fact]
    public void SubmitAnswer_YearIgnoredWhenGuessYearIsOff()
    {
        var game = CreateGameWithExtras(LiveGameExtras.None);
        var player = Join(game, "Anna");
        game.StartPlaying(T0);

        game.BuildPlayerView(player.Id)!.HasYearStep.Should().BeFalse();
        game.SubmitAnswer(player.Id, "The Cure", "a1", 1985, T0);
        game.Reveal(T0);

        var result = game.BuildPlayerView(player.Id)!.Result!;
        result.Points.Should().Be(20, "no year points, no speed bonus");
        result.CorrectYear.Should().BeNull();
        result.YourYear.Should().BeNull();
    }

    [Fact]
    public void FinalRound_DoublesPointsOnlyInTheLastRound()
    {
        var game = CreateGameWithExtras(LiveGameExtras.All with { SpeedBonus = false, GuessYear = false });
        var player = Join(game, "Anna");

        game.FinalRoundStartIndex.Should().Be(2);
        game.StartPlaying(T0);
        game.BuildPlayerView(player.Id)!.IsFinalRound.Should().BeFalse();
        game.SubmitAnswer(player.Id, "The Cure", "a1", T0);
        game.Reveal(T0);
        game.Next(T0); // standings
        game.Next(T0);
        game.Reveal(T0);
        game.Next(T0); // standings
        game.Next(T0);

        game.BuildPlayerView(player.Id)!.IsFinalRound.Should().BeTrue();
        game.BuildHostView().IsFinalRound.Should().BeTrue();
        game.SubmitAnswer(player.Id, "Robyn", "a3", T0);
        game.Reveal(T0);

        game.BuildPlayerView(player.Id)!.Result!.Points.Should().Be(40);
        game.BuildPlayerView(player.Id)!.Score.Should().Be(60);
    }

    [Fact]
    public void FinalRound_NoneWithOneRoundOrWhenTurnedOff()
    {
        CreateGameWithExtras(LiveGameExtras.All, TwoQuestions).FinalRoundStartIndex.Should().BeNull();
        CreateGameWithExtras(LiveGameExtras.All with { DoubleFinal = false }).FinalRoundStartIndex.Should().BeNull();
    }

    [Fact]
    public void PlayerView_DoesNotRevealTheYearBeforeTheReveal()
    {
        var game = CreateGameWithExtras(LiveGameExtras.All);
        var player = Join(game, "Anna");
        game.StartPlaying(T0);

        var json = JsonSerializer.Serialize(game.BuildPlayerView(player.Id));
        json.Should().NotContain("1985");
        game.BuildHostView().CorrectYear.Should().BeNull();
    }

    // ──────────────────────────────────────────────
    // Information hiding
    // ──────────────────────────────────────────────

    [Fact]
    public void PlayerView_NeverContainsAnswersBeforeReveal()
    {
        var game = CreateGame();
        var player = Join(game, "Anna");
        var other = Join(game, "Bo");
        game.StartPlaying(T0);
        game.SubmitAnswer(other.Id, "The Cure", "1985", T0);

        var view = game.BuildPlayerView(player.Id)!;
        var json = JsonSerializer.Serialize(view);

        view.QuestionText.Should().Be("Which year was this released?");
        view.Result.Should().BeNull();
        json.Should().NotContain("1985").And.NotContain("The Cure").And.NotContain("Close to Me");
        view.Leaderboard.Should().OnlyContain(e => e.Score == 0, "points are hidden until the reveal");
    }

    [Fact]
    public void PlayerView_AfterReveal_ShowsOwnResult()
    {
        var game = CreateGame();
        var player = Join(game, "Anna");
        game.StartPlaying(T0);
        game.SubmitAnswer(player.Id, "Cure", "1984", T0);
        game.Reveal(T0);

        var result = game.BuildPlayerView(player.Id)!.Result!;

        result.CorrectArtist.Should().Be("The Cure");
        result.CorrectAnswer.Should().Be("1985");
        result.ArtistCorrect.Should().BeTrue();
        result.AnswerCorrect.Should().BeFalse();
        result.Points.Should().Be(14);
        result.Breakdown.Artist.Should().Be(10);
        result.Breakdown.Speed.Should().Be(4);
    }

    [Fact]
    public void HostView_HidesDecisiveAnswersUntilRevealed()
    {
        var game = CreateGame(decisiveQuestion: "How many?");
        var player = Join(game, "Anna");
        game.StartPlaying(T0);
        game.Next(T0);
        game.Next(T0);
        game.Next(T0);
        game.Next(T0);
        game.Next(T0); // decisive

        game.SubmitDecisiveAnswer(player.Id, "40", T0).IsSuccess.Should().BeTrue();
        game.BuildHostView().DecisiveAnswers.Should().BeEmpty();
        game.BuildHostView().AnsweredCount.Should().Be(1);

        game.Reveal(T0);
        game.BuildHostView().DecisiveAnswers.Should().ContainSingle(a => a.Nickname == "Anna" && a.Answer == "40");
        game.BuildPlayerView(player.Id)!.DecisiveAnswer.Should().Be("42");
    }

    // ──────────────────────────────────────────────
    // Host controls
    // ──────────────────────────────────────────────

    [Fact]
    public void TeamScores_SumPlayersPlusAdjustments()
    {
        var game = CreateGame(teams: ["Red", "Blue"]);
        var a = Join(game, "A", "Red");
        var b = Join(game, "B", "Red");
        Join(game, "C", "Blue");
        game.StartPlaying(T0);
        game.SubmitAnswer(a.Id, "The Cure", "1985", T0.AddMinutes(1));
        game.SubmitAnswer(b.Id, "The Cure", "nope", T0.AddMinutes(1));
        game.Reveal(T0.AddMinutes(1));

        game.AdjustTeamScore("Blue", 7, T0).IsSuccess.Should().BeTrue();
        game.AdjustPlayerScore(b.Id, -3, T0).IsSuccess.Should().BeTrue();

        var teams = game.BuildHostView().Teams.ToDictionary(t => t.Name, t => t.Score);
        teams["Red"].Should().Be(20 + 10 - 3);
        teams["Blue"].Should().Be(7);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    [InlineData(-101)]
    public void AdjustPlayerScore_RejectsOutOfRange(int delta)
    {
        var game = CreateGame();
        var player = Join(game, "Anna");

        game.AdjustPlayerScore(player.Id, delta, T0).ApplicationError.Should().Be(LiveGameErrors.InvalidAdjustment);
    }

    [Fact]
    public void AdjustTeamScore_UnknownTeamFails()
    {
        CreateGame(teams: ["Red", "Blue"]).AdjustTeamScore("Green", 5, T0)
            .ApplicationError.Should().Be(LiveGameErrors.InvalidTeam);
    }

    [Fact]
    public void KickPlayer_RemovesPlayerAndBlocksRejoin()
    {
        var game = CreateGame();
        var player = Join(game, "Anna");
        game.SetPlayerConnection(player.Id, "conn-1", T0);

        var result = game.KickPlayer(player.Id, T0);

        result.Value.Should().Be("conn-1");
        game.PlayerCount.Should().Be(0);
        game.FindPlayer(player.Id, player.Key).Should().BeNull();
        game.KickPlayer(player.Id, T0).ApplicationError.Should().Be(LiveGameErrors.PlayerNotFound);
    }

    [Fact]
    public void DisconnectPlayer_IgnoresStaleConnection()
    {
        var game = CreateGame();
        var player = Join(game, "Anna");
        game.SetPlayerConnection(player.Id, "old", T0);
        game.SetPlayerConnection(player.Id, "new", T0);

        game.DisconnectPlayer(player.Id, "old", T0).Should().BeFalse();
        game.BuildHostView().Players.Single().Connected.Should().BeTrue();

        game.DisconnectPlayer(player.Id, "new", T0).Should().BeTrue();
        game.BuildHostView().Players.Single().Connected.Should().BeFalse();
    }

    [Fact]
    public void Actions_UpdateLastActivity()
    {
        var game = CreateGame();
        game.StartPlaying(T0.AddHours(1));

        game.LastActivityAt.Should().Be(T0.AddHours(1));
    }

    // ──────────────────────────────────────────────
    // Share links
    // ──────────────────────────────────────────────

    [Fact]
    public void BuildPlayerView_PublicQuiz_IncludesQuizId()
    {
        var quizId = Guid.NewGuid();
        var game = new LiveGame("ABC234", quizId, "Quiz", Guid.NewGuid(), TwoQuestions, null, null, [], T0, isPublicQuiz: true);
        var player = Join(game, "Anna");

        game.BuildPlayerView(player.Id)!.PublicQuizId.Should().Be(quizId);
    }

    [Fact]
    public void BuildPlayerView_PrivateQuiz_HidesQuizId()
    {
        var game = CreateGame();
        var player = Join(game, "Anna");

        game.BuildPlayerView(player.Id)!.PublicQuizId.Should().BeNull();
    }
}
