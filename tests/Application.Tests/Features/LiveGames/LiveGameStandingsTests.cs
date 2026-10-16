using System.Reflection;

using Application.Features.LiveGames;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.LiveGames;

/// <summary>The short leaderboard between questions: phase flow, rank changes and what players see.</summary>
public sealed class LiveGameStandingsTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 16, 20, 0, 0, TimeSpan.Zero);

    private static readonly LiveGameQuestion[] ThreeQuestions =
    [
        new(Guid.NewGuid(), "A", "Q1", "a1", "The Cure", "Close to Me"),
        new(Guid.NewGuid(), "A", "Q2", "a2", "ABBA", "Waterloo"),
        new(Guid.NewGuid(), "A", "Q3", "a3", "Robyn", "Dancing On My Own")
    ];

    private static LiveGame CreateGame(IReadOnlyList<string>? teams = null) =>
        new("ABC234", Guid.NewGuid(), "Quiz", Guid.NewGuid(), ThreeQuestions, null, null, teams ?? [], T0,
            extras: LiveGameExtras.None);

    private static Guid Join(LiveGame game, string nickname, string? team = null) =>
        game.AddPlayer(nickname, team, T0).Value.Id;

    /// <summary>Q1: Anna 20, Erik 10, Sara 0. Q2: Sara 20, Erik 0, Anna 0.</summary>
    private static (LiveGame Game, Guid Anna, Guid Erik, Guid Sara) PlayTwoQuestions()
    {
        var game = CreateGame();
        var anna = Join(game, "Anna");
        var erik = Join(game, "Erik");
        var sara = Join(game, "Sara");

        game.StartPlaying(T0);
        game.SubmitAnswer(anna, "The Cure", "a1", T0);
        game.SubmitAnswer(erik, "The Cure", "wrong", T0);
        game.Reveal(T0);
        game.Next(T0); // standings
        game.Next(T0); // Q2

        game.SubmitAnswer(sara, "ABBA", "a2", T0);
        game.Reveal(T0);
        return (game, anna, erik, sara);
    }

    [Fact]
    public void Next_AfterARevealedQuestion_ShowsStandings_ThenOpensTheNextQuestion()
    {
        var game = CreateGame();
        game.StartPlaying(T0);
        game.Reveal(T0);

        game.Next(T0);
        (game.Phase, game.CurrentIndex).Should().Be((LiveGamePhase.Standings, 0));

        game.Next(T0.AddSeconds(5));
        (game.Phase, game.CurrentIndex).Should().Be((LiveGamePhase.Question, 1));
    }

    [Fact]
    public void Next_AfterTheLastQuestion_SkipsStandings()
    {
        var game = CreateGame();
        game.StartPlaying(T0);
        for (var i = 0; i < ThreeQuestions.Length - 1; i++)
        {
            game.Reveal(T0);
            game.Next(T0);
            game.Next(T0);
        }

        game.Reveal(T0);
        game.Next(T0);

        game.Phase.Should().Be(LiveGamePhase.Finished, "the final podium follows the last question");
    }

    [Fact]
    public void Previous_FromStandings_ReturnsToTheReveal()
    {
        var game = CreateGame();
        game.StartPlaying(T0);
        game.Reveal(T0);
        game.Next(T0);

        game.Previous(T0).IsSuccess.Should().BeTrue();

        (game.Phase, game.CurrentIndex).Should().Be((LiveGamePhase.Reveal, 0));
    }

    [Fact]
    public void SpeedBonusTimer_StartsWhenTheNextQuestionOpens_NotDuringStandings()
    {
        var game = new LiveGame("ABC234", Guid.NewGuid(), "Quiz", Guid.NewGuid(), ThreeQuestions, null, null, [], T0,
            extras: LiveGameExtras.None with { SpeedBonus = true });
        var anna = Join(game, "Anna");
        game.StartPlaying(T0);
        game.Reveal(T0);
        game.Next(T0);                          // standings
        game.Next(T0.AddSeconds(60));           // Q2 opens a minute later
        game.SubmitAnswer(anna, "ABBA", "a2", T0.AddSeconds(62));
        game.Reveal(T0.AddSeconds(63));

        game.BuildPlayerView(anna)!.Result!.Breakdown.Speed.Should().Be(LiveGame.FastBonus);
    }

    [Fact]
    public void Rank_SharesPlacesOnEqualScores()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var d = Guid.NewGuid();

        var ranks = LiveGame.Rank(new Dictionary<Guid, int> { [a] = 30, [b] = 20, [c] = 20, [d] = 5 });

        ranks.Should().Equal(new Dictionary<Guid, int> { [a] = 1, [b] = 2, [c] = 2, [d] = 4 });
    }

    [Fact]
    public void HostView_HasRankChangesAndLastQuestionPoints()
    {
        var (game, anna, erik, sara) = PlayTwoQuestions();

        var players = game.BuildHostView().Players.ToDictionary(p => p.Id);

        // Before Q2: Anna 20 (1st), Erik 10 (2nd), Sara 0 (3rd). After: Anna 20, Sara 20, Erik 10.
        (players[anna].Rank, players[anna].PreviousRank, players[anna].LastQuestionPoints).Should().Be((1, 1, 0));
        (players[sara].Rank, players[sara].PreviousRank, players[sara].LastQuestionPoints).Should().Be((1, 3, 20));
        (players[erik].Rank, players[erik].PreviousRank, players[erik].LastQuestionPoints).Should().Be((3, 2, 0));
    }

    [Fact]
    public void PlayerView_HasOwnRankChange_AndOnlyTheClosestPlayerAhead()
    {
        var (game, anna, erik, _) = PlayTwoQuestions();

        var erikView = game.BuildPlayerView(erik)!;
        (erikView.Rank, erikView.PreviousRank, erikView.LastQuestionPoints).Should().Be((3, 2, 0));
        erikView.Ahead.Should().BeEquivalentTo(new LiveGameAheadEntry { Nickname = "Anna", Score = 20 },
            "Anna and Sara are tied above Erik; the earlier joiner is named");

        game.BuildPlayerView(anna)!.Ahead.Should().BeNull("nobody has more points than the leader");
    }

    [Fact]
    public void BeforeAnyReveal_ThereIsNoPreviousRank()
    {
        var game = CreateGame();
        var anna = Join(game, "Anna");
        game.StartPlaying(T0);

        var view = game.BuildPlayerView(anna)!;
        view.PreviousRank.Should().BeNull();
        view.LastQuestionPoints.Should().Be(0);
        game.BuildHostView().Players.Single().PreviousRank.Should().BeNull();
    }

    [Fact]
    public void Teams_HaveRankChangesAndLastQuestionPoints()
    {
        var game = CreateGame(teams: ["Röd", "Blå"]);
        var anna = Join(game, "Anna", "Röd");
        var erik = Join(game, "Erik", "Blå");
        game.StartPlaying(T0);
        game.SubmitAnswer(anna, "The Cure", "a1", T0);
        game.Reveal(T0);
        game.Next(T0);
        game.Next(T0);
        game.SubmitAnswer(erik, "ABBA", "a2", T0);
        game.SubmitAnswer(anna, "nope", "nope", T0);
        game.Reveal(T0);

        var blue = game.BuildHostView().Teams.Single(t => t.Name == "Blå");
        (blue.Rank, blue.PreviousRank, blue.LastQuestionPoints).Should().Be((1, 2, 20));
    }

    [Fact]
    public void PlayerView_ExposesOnlyOwnStandingsFields()
    {
        var names = typeof(LiveGamePlayerView).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name).ToList();

        names.Should().Contain([nameof(LiveGamePlayerView.Rank), nameof(LiveGamePlayerView.PreviousRank),
            nameof(LiveGamePlayerView.LastQuestionPoints), nameof(LiveGamePlayerView.Ahead)]);
        typeof(LiveGameAheadEntry).GetProperties().Select(p => p.Name).Should().BeEquivalentTo(["Nickname", "Score"]);
        names.Should().NotContain(n => n.Contains("Away", StringComparison.OrdinalIgnoreCase));
    }
}
