using Application.Common.MultipleChoice;
using Application.Features.LiveGames;

using FluentAssertions;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.LiveGames;

/// <summary>The Ready screen and its countdown, and the server-side answer window for multiple choice.</summary>
public sealed class LiveGameTimingTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 16, 20, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset At(double seconds) => T0.AddSeconds(seconds);

    private static LiveGameQuestion Trivia(int section = 0)
    {
        var id = Guid.NewGuid();
        var choice = MultipleChoiceRules.Arrange(id, "Stockholm", ["Göteborg", "Malmö", "Uppsala"]);
        return new LiveGameQuestion(id, $"Round {section + 1}", "Vilken är Sveriges huvudstad?", "Stockholm", null, null, section, null, choice);
    }

    private static LiveGame CreateTrivia(int questions = 2) =>
        new("TIM234", Guid.NewGuid(), "Frågesport", Guid.NewGuid(),
            [.. Enumerable.Range(0, questions).Select(_ => Trivia())], null, null, [], T0, false, null, LiveGameMode.Trivia);

    private static LiveGame CreateClassic() =>
        new("CLA234", Guid.NewGuid(), "Quiz", Guid.NewGuid(),
            [new LiveGameQuestion(Guid.NewGuid(), "A", "Which city?", "Paris", "ABBA", "Waterloo")], null, null, [], T0);

    private static LiveGamePlayer Connected(LiveGame game, string nickname)
    {
        var player = game.AddPlayer(nickname, null, T0).Value;
        game.SetPlayerConnection(player.Id, $"conn-{nickname}", T0);
        return player;
    }

    private static int Correct(LiveGame game, int index) => game.Questions[index].Choice!.CorrectIndex;

    // ──────────────────────────────────────────────
    // Ready screen
    // ──────────────────────────────────────────────

    [Fact]
    public void Start_ShowsTheReadyScreen_NotTheFirstQuestion()
    {
        var game = CreateTrivia();

        game.Start(T0).IsSuccess.Should().BeTrue();

        game.Phase.Should().Be(LiveGamePhase.Ready);
        game.CurrentIndex.Should().Be(-1);
        game.BuildHostView().CountdownStarted.Should().BeFalse();
    }

    [Fact]
    public void Next_OnReady_StartsTheCountdown_AndTheTimerOpensTheFirstQuestionWhenItEnds()
    {
        var game = CreateTrivia();
        var player = Connected(game, "Anna");
        game.Start(T0);

        game.Next(At(1));
        game.BuildHostView().CountdownStarted.Should().BeTrue();
        game.BuildPlayerView(player.Id)!.CountdownStarted.Should().BeTrue();

        game.AdvanceTimers(At(3.9)).Should().BeFalse();
        game.Phase.Should().Be(LiveGamePhase.Ready);

        game.AdvanceTimers(At(4)).Should().BeTrue();
        (game.Phase, game.CurrentIndex).Should().Be((LiveGamePhase.Question, 0));
    }

    [Fact]
    public void QuestionTimer_StartsWhenTheFirstQuestionOpens_NotDuringTheReadyScreen()
    {
        var game = CreateTrivia();
        var player = Connected(game, "Anna");
        game.Start(T0);
        game.Next(At(30));                // a long wait on the Ready screen, then the countdown
        game.AdvanceTimers(At(33));       // question opens at 33

        game.SubmitChoice(player.Id, Correct(game, 0), At(33)).IsSuccess.Should().BeTrue();
        game.Reveal(At(34));

        game.BuildPlayerView(player.Id)!.Result!.Points.Should().Be(20, "an instant answer earns the full speed bonus");
    }

    [Fact]
    public void Next_DuringTheCountdown_SkipsTheRestOfIt()
    {
        var game = CreateTrivia();
        game.Start(T0);
        game.Next(At(1));

        game.Next(At(2));

        (game.Phase, game.CurrentIndex).Should().Be((LiveGamePhase.Question, 0));
        game.AdvanceTimers(At(4)).Should().BeFalse("the countdown no longer applies once the question is open");
    }

    [Fact]
    public void Previous_FromReady_ReturnsToTheLobby_AndCancelsTheCountdown()
    {
        var game = CreateTrivia();
        game.Start(T0);
        game.Next(At(1));

        game.Previous(At(2)).IsSuccess.Should().BeTrue();

        game.Phase.Should().Be(LiveGamePhase.Lobby);
        game.AdvanceTimers(At(10)).Should().BeFalse();
        game.Phase.Should().Be(LiveGamePhase.Lobby);
    }

    [Fact]
    public void Players_CanJoinDuringReady_AndLandOnTheFirstQuestion()
    {
        var game = CreateTrivia();
        game.Start(T0);

        var late = game.AddPlayer("Sen", null, At(1));
        late.IsSuccess.Should().BeTrue();
        game.BuildPlayerView(late.Value.Id)!.Phase.Should().Be(LiveGamePhase.Ready);

        game.Next(At(2));
        game.AdvanceTimers(At(5));

        var view = game.BuildPlayerView(late.Value.Id)!;
        (view.Phase, view.CurrentIndex).Should().Be((LiveGamePhase.Question, 0));
        game.SubmitChoice(late.Value.Id, Correct(game, 0), At(6)).IsSuccess.Should().BeTrue();
    }

    // ──────────────────────────────────────────────
    // Answer window and automatic reveal
    // ──────────────────────────────────────────────

    [Fact]
    public void LateAnswer_IsRejected_AfterTheWindowAndGrace_ButAcceptedWithinGrace()
    {
        var game = CreateTrivia();
        var onTime = Connected(game, "Anna");
        var late = Connected(game, "Erik");
        game.StartPlaying(T0);

        game.SubmitChoice(onTime.Id, Correct(game, 0), At(20.4)).IsSuccess.Should().BeTrue("within the 500 ms grace");
        game.SubmitChoice(late.Id, Correct(game, 0), At(20.6)).ApplicationError.Should().Be(LiveGameErrors.AnswersClosed);
    }

    [Fact]
    public void AutoReveal_FiresWhenTheWindowAndGraceEnd()
    {
        var game = CreateTrivia();
        Connected(game, "Anna");
        game.StartPlaying(T0);

        game.AdvanceTimers(At(20.4)).Should().BeFalse();
        game.Phase.Should().Be(LiveGamePhase.Question);

        game.AdvanceTimers(At(20.5)).Should().BeTrue();
        game.Phase.Should().Be(LiveGamePhase.Reveal);
        game.AdvanceTimers(At(25)).Should().BeFalse("already revealed");
    }

    [Fact]
    public void UnansweredPlayers_GetZero_AndNoAnswerInTheirResult()
    {
        var game = CreateTrivia();
        var answered = Connected(game, "Anna");
        var silent = Connected(game, "Erik");
        game.StartPlaying(T0);
        game.SubmitChoice(answered.Id, Correct(game, 0), At(2));

        game.AdvanceTimers(At(21));

        var result = game.BuildPlayerView(silent.Id)!.Result!;
        result.Points.Should().Be(0);
        result.YourChoice.Should().BeNull();
        game.BuildHostView().Players.Single(p => p.Id == silent.Id).Score.Should().Be(0);
    }

    [Fact]
    public void EveryoneAnswered_RevealsAfterAShortBeat()
    {
        var game = CreateTrivia();
        var anna = Connected(game, "Anna");
        var erik = Connected(game, "Erik");
        game.StartPlaying(T0);

        game.SubmitChoice(anna.Id, Correct(game, 0), At(2));
        game.AdvanceTimers(At(3.5)).Should().BeFalse("Erik hasn't answered");

        game.SubmitChoice(erik.Id, Correct(game, 0), At(4));
        game.AdvanceTimers(At(4.5)).Should().BeFalse("the beat after the last answer");
        game.AdvanceTimers(At(5)).Should().BeTrue();
        game.Phase.Should().Be(LiveGamePhase.Reveal);
    }

    [Fact]
    public void EveryoneAnswered_IgnoresDisconnectedPlayers()
    {
        var game = CreateTrivia();
        var anna = Connected(game, "Anna");
        var gone = Connected(game, "Erik");
        game.DisconnectPlayer(gone.Id, "conn-Erik", T0);
        game.StartPlaying(T0);

        game.SubmitChoice(anna.Id, Correct(game, 0), At(2));

        game.AdvanceTimers(At(3)).Should().BeTrue();
    }

    [Fact]
    public void ManualReveal_CancelsTheTimer()
    {
        var game = CreateTrivia();
        Connected(game, "Anna");
        game.StartPlaying(T0);

        game.Next(At(5)); // reveal
        game.Next(At(6)); // standings

        game.AdvanceTimers(At(21)).Should().BeFalse("the reveal already happened");
        game.Phase.Should().Be(LiveGamePhase.Standings);
    }

    [Fact]
    public void Previous_And_Finish_CancelTheTimer()
    {
        var game = CreateTrivia();
        Connected(game, "Anna");
        game.StartPlaying(T0);
        game.Next(At(5));  // reveal Q1
        game.Next(At(6));  // standings
        game.Next(At(7));  // Q2 opens at 7

        game.Previous(At(8)); // back to Q1, shown revealed
        game.AdvanceTimers(At(40)).Should().BeFalse();
        game.Phase.Should().Be(LiveGamePhase.Reveal);

        game.Next(At(41)); // standings
        game.Next(At(42)); // Q2 reopens at 42
        game.Finish(At(43));
        game.AdvanceTimers(At(80)).Should().BeFalse();
        game.Phase.Should().Be(LiveGamePhase.Finished);
    }

    [Fact]
    public void ClassicQuestions_HaveNoServerWindow()
    {
        var game = CreateClassic();
        var player = Connected(game, "Anna");
        game.StartPlaying(T0);

        game.AdvanceTimers(At(120)).Should().BeFalse();
        game.Phase.Should().Be(LiveGamePhase.Question);
        game.AnswerDeadline.Should().BeNull();
        game.SubmitAnswer(player.Id, "ABBA", "Paris", At(121)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void AwayTime_IsClampedToTheWindow_EndingAtTheAutoReveal()
    {
        var game = CreateTrivia();
        var player = Connected(game, "Anna");
        game.StartPlaying(T0);

        game.ReportPageHidden(player.Id, At(10));
        game.AdvanceTimers(At(20.5));            // auto reveal closes the window at 20.5
        game.ReportPageVisible(player.Id, null, At(60));

        var summary = game.BuildHostView().Players.Single(p => p.Id == player.Id);
        summary.AwaySecondsTotal.Should().Be(11, "10.5 s away while the question was open, rounded");
    }

    // ──────────────────────────────────────────────
    // Party: the answer window follows the song clip
    // ──────────────────────────────────────────────

    private static LiveGame CreateParty(int questions = 2) =>
        new("PAR234", Guid.NewGuid(), "Party", Guid.NewGuid(),
            [.. Enumerable.Range(0, questions).Select(_ => Trivia())], null, null, [], T0, false, null, LiveGameMode.Party);

    [Fact]
    public void AnswerWindow_Is30SecondsForParty_And20ForTrivia()
    {
        CreateParty().AnswerWindow.Should().Be(TimeSpan.FromSeconds(30));
        CreateTrivia().AnswerWindow.Should().Be(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void Party_AcceptsAnswersUntilTheClipEnds_AndRevealsThen()
    {
        var game = CreateParty();
        var anna = Connected(game, "Anna");
        Connected(game, "Erik");
        game.StartPlaying(T0);

        game.SubmitChoice(anna.Id, Correct(game, 0), At(25)).IsSuccess.Should().BeTrue("a trivia question would be closed by now");
        game.AdvanceTimers(At(30.4)).Should().BeFalse();
        game.AdvanceTimers(At(30.5)).Should().BeTrue();
        game.Phase.Should().Be(LiveGamePhase.Reveal);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(15, 5)]
    [InlineData(30, 0)]
    public void PartySpeedBonus_ScalesOverTheWholeClip(double elapsed, int expectedSpeed)
    {
        var points = LiveGame.CalculateChoicePoints(true, TimeSpan.FromSeconds(elapsed), LiveGame.PartyAnswerWindow, speedBonus: true, finalRound: false);

        points.Speed.Should().Be(expectedSpeed);
        points.Answer.Should().Be(10);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 5)]
    [InlineData(20, 0)]
    public void TriviaSpeedBonus_ScalesOverTwentySeconds(double elapsed, int expectedSpeed) =>
        LiveGame.CalculateChoicePoints(true, TimeSpan.FromSeconds(elapsed), LiveGame.ChoiceAnswerWindow, speedBonus: true, finalRound: false)
            .Speed.Should().Be(expectedSpeed);

    [Fact]
    public void Views_CarryTheOpenTimeAndWindow_ForTheClientsCountdownAndSong()
    {
        var game = CreateParty();
        var player = Connected(game, "Anna");
        game.StartPlaying(T0);

        var host = game.BuildHostView();
        host.QuestionOpenedAt.Should().Be(T0);
        host.AnswerWindowSeconds.Should().Be(30);
        game.BuildPlayerView(player.Id)!.QuestionOpenedAt.Should().Be(T0);
        game.BuildTvView(At(1)).QuestionOpenedAt.Should().Be(T0);

        game.AdvanceTimers(At(31));
        game.BuildHostView().QuestionOpenedAt.Should().BeNull("only an open question has a running countdown");
    }
}
