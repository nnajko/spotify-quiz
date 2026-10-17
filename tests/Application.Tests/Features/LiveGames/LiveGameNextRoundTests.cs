using Application.Features.LiveGames;

using FluentAssertions;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.LiveGames;

public sealed class LiveGameNextRoundTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 18, 20, 0, 0, TimeSpan.Zero);

    private static LiveGameQuestion Question(string answer) =>
        new(Guid.NewGuid(), "Round", "What city?", answer, "ABBA", "Waterloo");

    private static LiveGameRound NextRound(params string[] answers) =>
        new(Guid.NewGuid(), "Round two", answers.Select(Question).ToList(), null, null, IsPublicQuiz: false, LiveGameMode.Classic);

    private static LiveGame CreateGame(IReadOnlyList<string>? teams = null) =>
        new("ABC234", Guid.NewGuid(), "Round one", Guid.NewGuid(), [Question("Paris")], null, null, teams ?? [], T0);

    /// <summary>Plays the single question with <paramref name="answer"/> and finishes the game.</summary>
    private static void PlayOneQuestion(LiveGame game, Guid playerId, string answer)
    {
        game.StartPlaying(T0);
        game.SubmitAnswer(playerId, "ABBA", answer, T0).IsSuccess.Should().BeTrue();
        game.Reveal(T0);
        game.Finish(T0);
    }

    [Fact]
    public void StartNextRound_KeepsCodePlayersAndTeams_AndGoesToReady()
    {
        var game = CreateGame(teams: ["Red", "Blue"]);
        var anna = game.AddPlayer("Anna", "Red", T0).Value;
        var erik = game.AddPlayer("Erik", "Blue", T0).Value;
        PlayOneQuestion(game, anna.Id, "Paris");

        var result = game.StartNextRound(NextRound("Rome", "Oslo"), T0);

        result.IsSuccess.Should().BeTrue();
        game.Code.Should().Be("ABC234");
        game.Phase.Should().Be(LiveGamePhase.Ready);
        game.CurrentIndex.Should().Be(-1);
        game.RoundNumber.Should().Be(2);
        game.QuizTitle.Should().Be("Round two");
        game.Questions.Should().HaveCount(2);
        game.FindPlayer(anna.Id, anna.Key).Should().NotBeNull("players keep their identity, so phones stay in the game");
        game.FindPlayer(erik.Id, erik.Key)!.Team.Should().Be("Blue");
        game.Teams.Should().Equal("Red", "Blue");
    }

    [Fact]
    public void StartNextRound_ResetsRoundScores_AndKeepsEveningTotals()
    {
        var game = CreateGame();
        var anna = game.AddPlayer("Anna", null, T0).Value;
        var erik = game.AddPlayer("Erik", null, T0).Value;
        PlayOneQuestion(game, anna.Id, "Paris");
        var roundOne = game.BuildPlayerView(anna.Id)!.Score;
        roundOne.Should().BePositive();

        game.StartNextRound(NextRound("Rome"), T0);

        var annaView = game.BuildPlayerView(anna.Id)!;
        annaView.Score.Should().Be(0, "every round starts at 0");
        annaView.EveningScore.Should().Be(roundOne);
        annaView.RoundNumber.Should().Be(2);
        annaView.HasAnswered.Should().BeFalse();

        // Erik wins round two; the evening total adds both rounds
        game.StartPlaying(T0);
        game.SubmitAnswer(erik.Id, "ABBA", "Rome", T0);
        game.Reveal(T0);
        var host = game.BuildHostView();
        host.RoundNumber.Should().Be(2);
        host.Players.Single(p => p.Id == anna.Id).EveningScore.Should().Be(roundOne);
        host.Players.Single(p => p.Id == erik.Id).EveningScore.Should().Be(host.Players.Single(p => p.Id == erik.Id).Score);
        game.BuildTvView(T0).Players.Single(p => p.Id == anna.Id).EveningScore.Should().Be(roundOne);
    }

    [Fact]
    public void StartNextRound_TeamEveningTotalsAddUp()
    {
        var game = CreateGame(teams: ["Red", "Blue"]);
        var anna = game.AddPlayer("Anna", "Red", T0).Value;
        PlayOneQuestion(game, anna.Id, "Paris");
        var redRoundOne = game.BuildHostView().Teams.Single(t => t.Name == "Red").Score;

        game.StartNextRound(NextRound("Rome"), T0);

        var red = game.BuildHostView().Teams.Single(t => t.Name == "Red");
        red.Score.Should().Be(0);
        red.EveningScore.Should().Be(redRoundOne);
    }

    [Fact]
    public void StartNextRound_ResetsAwayTimeAndScoreAdjustments()
    {
        var game = CreateGame();
        var anna = game.AddPlayer("Anna", null, T0).Value;
        game.AdjustPlayerScore(anna.Id, 5, T0);
        game.StartPlaying(T0);
        game.ReportPageHidden(anna.Id, T0);
        game.ReportPageVisible(anna.Id, null, T0.AddSeconds(8));
        game.Finish(T0.AddSeconds(9));

        game.StartNextRound(NextRound("Rome"), T0.AddMinutes(1));

        var summary = game.BuildHostView().Players.Single();
        summary.Score.Should().Be(0);
        summary.AwaySecondsTotal.Should().Be(0);
        summary.EveningScore.Should().Be(5);
    }

    [Fact]
    public void StartNextRound_OnlyAfterTheGameHasFinished()
    {
        var game = CreateGame();
        game.AddPlayer("Anna", null, T0);
        game.StartPlaying(T0);

        game.StartNextRound(NextRound("Rome"), T0).ApplicationError.Should().Be(LiveGameErrors.InvalidPhase);
    }

    [Fact]
    public void StartNextRound_WithoutQuestions_Fails()
    {
        var game = CreateGame();
        game.Finish(T0);

        game.StartNextRound(NextRound(), T0).ApplicationError.Should().Be(LiveGameErrors.NoQuestions);
    }

    [Fact]
    public void StartNextRound_NewPlayersCanJoinInReady()
    {
        var game = CreateGame();
        game.Finish(T0);
        game.StartNextRound(NextRound("Rome"), T0);

        game.AddPlayer("Sara", null, T0).IsSuccess.Should().BeTrue();
        game.BuildPlayerView(game.BuildHostView().Players.Single().Id)!.EveningScore.Should().Be(0);
    }
}
