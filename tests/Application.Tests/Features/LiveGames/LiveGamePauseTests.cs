using Application.Common.MultipleChoice;
using Application.Features.LiveGames;

using FluentAssertions;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.LiveGames;

/// <summary>"Pausa": the host freezes the game; timers, answers and away time stop until "Fortsätt".</summary>
public sealed class LiveGamePauseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 18, 20, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset At(double seconds) => T0.AddSeconds(seconds);

    private static LiveGameQuestion Trivia()
    {
        var id = Guid.NewGuid();
        var choice = MultipleChoiceRules.Arrange(id, "Stockholm", ["Göteborg", "Malmö", "Uppsala"]);
        return new LiveGameQuestion(id, "Round 1", "Vilken är Sveriges huvudstad?", "Stockholm", null, null, 0, null, choice);
    }

    private static LiveGame CreateTrivia(int questions = 2) =>
        new("PAU234", Guid.NewGuid(), "Frågesport", Guid.NewGuid(),
            [.. Enumerable.Range(0, questions).Select(_ => Trivia())], null, null, [], T0, false, null, LiveGameMode.Trivia);

    private static LiveGamePlayer Connected(LiveGame game, string nickname)
    {
        var player = game.AddPlayer(nickname, null, T0).Value;
        game.SetPlayerConnection(player.Id, $"conn-{nickname}", T0);
        return player;
    }

    private static int Correct(LiveGame game) => game.Questions[game.CurrentIndex].Choice!.CorrectIndex;

    private static int ScoreOf(LiveGame game, Guid playerId) =>
        game.BuildHostView().Players.Single(p => p.Id == playerId).Score;

    // Pauses at `pauseAt`, resumes at `resumeAt` and lets the 3-2-1 run out.
    private static DateTimeOffset PauseAndResume(LiveGame game, double pauseAt, double resumeAt)
    {
        game.Pause(At(pauseAt)).IsSuccess.Should().BeTrue();
        game.Resume(At(resumeAt)).IsSuccess.Should().BeTrue();
        var resumed = At(resumeAt) + LiveGame.ResumeCountdown;
        game.AdvanceTimers(resumed).Should().BeTrue();
        return resumed;
    }

    [Fact]
    public void Pause_ShiftsTheAnswerDeadlineByThePauseLength()
    {
        var game = CreateTrivia();
        Connected(game, "Anna");
        game.StartPlaying(At(0));
        var deadline = game.AnswerDeadline!.Value;

        var resumed = PauseAndResume(game, pauseAt: 5, resumeAt: 65);

        // Paused at 5 s and continued at 68 s (after the 3-2-1): 63 s later than before
        game.AnswerDeadline.Should().Be(deadline + (resumed - At(5)));
        game.IsPaused.Should().BeFalse();
    }

    [Fact]
    public void WhilePaused_TheQuestionIsNotRevealedAutomatically()
    {
        var game = CreateTrivia();
        Connected(game, "Anna");
        game.StartPlaying(At(0));

        game.Pause(At(5));

        game.AdvanceTimers(At(500)).Should().BeFalse();
        game.Phase.Should().Be(LiveGamePhase.Question);
        game.AnswerDeadline.Should().BeNull();
    }

    [Fact]
    public void WhilePaused_AnswersAreRefused()
    {
        var game = CreateTrivia();
        var player = Connected(game, "Anna");
        game.StartPlaying(At(0));

        game.Pause(At(5));

        game.SubmitChoice(player.Id, Correct(game), At(6)).ApplicationError.Should().Be(LiveGameErrors.Paused);
        game.SubmitAnswer(player.Id, "a", "b", At(6)).ApplicationError.Should().Be(LiveGameErrors.Paused);
    }

    [Fact]
    public void DuringTheResumeCountdown_AnswersAreStillRefused_ThenAccepted()
    {
        var game = CreateTrivia();
        var player = Connected(game, "Anna");
        game.StartPlaying(At(0));
        game.Pause(At(5));
        game.Resume(At(10));

        game.IsPaused.Should().BeTrue("the 3-2-1 runs before the question continues");
        game.SubmitChoice(player.Id, Correct(game), At(11)).ApplicationError.Should().Be(LiveGameErrors.Paused);

        game.AdvanceTimers(At(13)).Should().BeTrue();
        game.SubmitChoice(player.Id, Correct(game), At(14)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void SpeedBonus_IsComputedOnActiveTimeOnly()
    {
        var paused = CreateTrivia();
        var pausedPlayer = Connected(paused, "Anna");
        paused.StartPlaying(At(0));
        var resumed = PauseAndResume(paused, pauseAt: 2, resumeAt: 40);
        // 2 s before the pause + 1 s after it = 3 s of active time
        paused.SubmitChoice(pausedPlayer.Id, Correct(paused), resumed.AddSeconds(1)).IsSuccess.Should().BeTrue();
        paused.Reveal(resumed.AddSeconds(2));

        var reference = CreateTrivia();
        var referencePlayer = Connected(reference, "Anna");
        reference.StartPlaying(At(0));
        reference.SubmitChoice(referencePlayer.Id, Correct(reference), At(3)).IsSuccess.Should().BeTrue();
        reference.Reveal(At(4));

        ScoreOf(paused, pausedPlayer.Id).Should().Be(ScoreOf(reference, referencePlayer.Id));
    }

    [Fact]
    public void AwayTime_IsNotCountedDuringThePause()
    {
        var game = CreateTrivia();
        var player = Connected(game, "Anna");
        game.StartPlaying(At(0));

        game.ReportPageHidden(player.Id, At(2));
        var resumed = PauseAndResume(game, pauseAt: 4, resumeAt: 104);
        game.ReportPageVisible(player.Id, reportedAwaySeconds: null, resumed.AddSeconds(3));

        var summary = game.BuildHostView().Players.Single();
        summary.AwaySecondsThisQuestion.Should().Be(5, "2 s before the pause and 3 s after it");
    }

    [Fact]
    public void NavigationIsBlockedWhilePaused_ButFinishWorks()
    {
        var game = CreateTrivia();
        game.StartPlaying(At(0));
        game.Pause(At(1));

        game.Next(At(2)).ApplicationError.Should().Be(LiveGameErrors.Paused);
        game.Reveal(At(2)).ApplicationError.Should().Be(LiveGameErrors.Paused);
        game.Previous(At(2)).ApplicationError.Should().Be(LiveGameErrors.Paused);
        game.ShowScoreboard(At(2)).ApplicationError.Should().Be(LiveGameErrors.Paused);

        game.Finish(At(3));
        game.Phase.Should().Be(LiveGamePhase.Finished);
        game.IsPaused.Should().BeFalse();
    }

    [Theory]
    [InlineData(LiveGamePhase.Lobby)]
    [InlineData(LiveGamePhase.Ready)]
    [InlineData(LiveGamePhase.Reveal)]
    [InlineData(LiveGamePhase.Standings)]
    public void OutsideAQuestion_PauseIsABreakScreen_AndResumeIsImmediate(LiveGamePhase phase)
    {
        var game = CreateTrivia();
        Connected(game, "Anna");
        if (phase != LiveGamePhase.Lobby)
        {
            game.Start(At(0));
        }

        if (phase is LiveGamePhase.Reveal or LiveGamePhase.Standings)
        {
            game.Next(At(0));
            game.Next(At(0));
            game.Reveal(At(1));
        }

        if (phase == LiveGamePhase.Standings)
        {
            game.Next(At(2));
        }

        game.Phase.Should().Be(phase);

        game.Pause(At(5)).IsSuccess.Should().BeTrue();
        game.BuildHostView().Paused.Should().BeTrue();

        game.Resume(At(9)).IsSuccess.Should().BeTrue();
        game.IsPaused.Should().BeFalse();
        game.Phase.Should().Be(phase);
    }

    [Fact]
    public void PausingTheReadyCountdown_RestartsItAfterResume()
    {
        var game = CreateTrivia();
        game.Start(At(0));
        game.Next(At(1)); // countdown starts

        game.Pause(At(2));
        game.AdvanceTimers(At(30)).Should().BeFalse();
        game.Phase.Should().Be(LiveGamePhase.Ready);

        game.Resume(At(30));
        game.AdvanceTimers(At(33)).Should().BeTrue(); // the resume 3-2-1 ends, the start countdown restarts
        game.BuildHostView().CountdownStarted.Should().BeTrue();
        game.AdvanceTimers(At(36)).Should().BeTrue();
        game.Phase.Should().Be(LiveGamePhase.Question);
    }

    [Fact]
    public void Views_ShowThePause_AndTheFrozenSecondsLeft()
    {
        var game = CreateTrivia();
        var player = Connected(game, "Anna");
        game.StartPlaying(At(0));

        game.Pause(At(5));
        game.Resume(At(50));

        var host = game.BuildHostView();
        host.Paused.Should().BeTrue();
        host.PausedAt.Should().Be(At(5));
        host.ResumeAt.Should().Be(At(50) + LiveGame.ResumeCountdown);
        host.PausedSecondsLeft.Should().Be(15);

        var playerView = game.BuildPlayerView(player.Id)!;
        playerView.Paused.Should().BeTrue();
        playerView.PausedSecondsLeft.Should().Be(15);

        var tv = game.BuildTvView(At(40));
        tv.Paused.Should().BeTrue();
        tv.SecondsLeft.Should().Be(15, "the TV's countdown is frozen while paused");
    }

    [Fact]
    public void PausingAgainDuringTheResumeCountdown_CancelsTheResume()
    {
        var game = CreateTrivia();
        game.StartPlaying(At(0));
        game.Pause(At(5));
        game.Resume(At(10));

        game.Pause(At(11));

        game.AdvanceTimers(At(20)).Should().BeFalse();
        game.IsPaused.Should().BeTrue();
        game.BuildHostView().ResumeAt.Should().BeNull();
    }

    [Fact]
    public void PausingAFinishedGame_Fails()
    {
        var game = CreateTrivia();
        game.Finish(At(0));

        game.Pause(At(1)).ApplicationError.Should().Be(LiveGameErrors.InvalidPhase);
    }
}
