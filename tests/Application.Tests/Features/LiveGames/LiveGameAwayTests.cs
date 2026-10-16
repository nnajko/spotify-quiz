using System.Reflection;

using Application.Features.LiveGames;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.LiveGames;

/// <summary>Time a player's page was hidden or disconnected while a question was open (host only).</summary>
public sealed class LiveGameAwayTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 16, 20, 0, 0, TimeSpan.Zero);

    private static readonly LiveGameQuestion[] TwoQuestions =
    [
        new(Guid.NewGuid(), "Section A", "Which year was this released?", "1985", "The Cure", "Close to Me"),
        new(Guid.NewGuid(), "Section A", "What city is mentioned?", "Paris", "ABBA", "Waterloo")
    ];

    private static DateTimeOffset At(int seconds) => T0.AddSeconds(seconds);

    private static (LiveGame Game, LiveGamePlayer Player) CreateGameWithPlayer()
    {
        var game = new LiveGame("ABC234", Guid.NewGuid(), "Quiz", Guid.NewGuid(), TwoQuestions, null, null, [], T0);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.SetPlayerConnection(player.Id, "conn-1", T0);
        return (game, player);
    }

    private static LiveGamePlayerSummary Summary(LiveGame game) => game.BuildHostView().Players.Single();

    [Fact]
    public void HiddenAndVisible_DuringQuestion_CountsTheTimeAway()
    {
        var (game, player) = CreateGameWithPlayer();
        game.StartPlaying(At(0));

        game.ReportPageHidden(player.Id, At(5));
        Summary(game).IsAwayNow.Should().BeTrue();
        game.ReportPageVisible(player.Id, reportedAwaySeconds: 99, At(17));

        var summary = Summary(game);
        summary.IsAwayNow.Should().BeFalse();
        summary.AwaySecondsThisQuestion.Should().Be(12, "the server's own timestamps win over the phone's report");
        summary.AwaySecondsTotal.Should().Be(12);
    }

    [Fact]
    public void AwayTime_AccumulatesOverQuestions_AndThisQuestionFollowsTheCurrentOne()
    {
        var (game, player) = CreateGameWithPlayer();
        game.StartPlaying(At(0));
        game.ReportPageHidden(player.Id, At(2));
        game.ReportPageVisible(player.Id, null, At(10));
        game.Reveal(At(20));
        Summary(game).AwaySecondsThisQuestion.Should().Be(8);

        game.Next(At(22)); // standings
        game.Next(At(25));
        game.ReportPageHidden(player.Id, At(30));
        game.ReportPageVisible(player.Id, null, At(33));
        game.Reveal(At(40));

        var summary = Summary(game);
        summary.AwaySecondsThisQuestion.Should().Be(3);
        summary.AwaySecondsTotal.Should().Be(11);
    }

    [Fact]
    public void AwayTime_OutsideOpenQuestions_IsNotCounted()
    {
        var (game, player) = CreateGameWithPlayer();

        // Away in the lobby, back before the first question opens
        game.ReportPageHidden(player.Id, At(0));
        game.ReportPageVisible(player.Id, null, At(30));
        game.StartPlaying(At(40));
        game.Reveal(At(50));

        // Away during the reveal and back before the next question
        game.ReportPageHidden(player.Id, At(55));
        game.ReportPageVisible(player.Id, null, At(70));

        Summary(game).AwaySecondsTotal.Should().Be(0);
    }

    [Fact]
    public void AwayTime_IsClampedToTheWindowTheQuestionWasOpen()
    {
        var (game, player) = CreateGameWithPlayer();
        game.ReportPageHidden(player.Id, At(0));  // left in the lobby
        game.StartPlaying(At(10));                       // question 1 open 10–30
        game.Reveal(At(30));
        game.Next(At(40));                        // standings
        game.Next(At(60));                        // question 2 open 60–65
        game.ReportPageVisible(player.Id, null, At(65));

        var summary = Summary(game);
        summary.AwaySecondsTotal.Should().Be(25, "20 s of question 1 and 5 s of question 2");
        summary.AwaySecondsThisQuestion.Should().Be(5);
    }

    [Fact]
    public void StillAwayAtReveal_IsCountedAtTheReveal()
    {
        var (game, player) = CreateGameWithPlayer();
        game.StartPlaying(At(0));
        game.ReportPageHidden(player.Id, At(4));
        game.Reveal(At(20));

        var summary = Summary(game);
        summary.IsAwayNow.Should().BeTrue();
        summary.AwaySecondsThisQuestion.Should().Be(16);

        // Coming back later doesn't add the time after the reveal
        game.ReportPageVisible(player.Id, null, At(90));
        Summary(game).AwaySecondsTotal.Should().Be(16);
    }

    [Fact]
    public void Disconnect_CountsAsAway_UntilThePlayerReconnects()
    {
        var (game, player) = CreateGameWithPlayer();
        game.StartPlaying(At(0));
        game.DisconnectPlayer(player.Id, "conn-1", At(5)).Should().BeTrue();
        Summary(game).IsAwayNow.Should().BeTrue();

        game.SetPlayerConnection(player.Id, "conn-2", At(14));

        Summary(game).AwaySecondsThisQuestion.Should().Be(9);
    }

    [Fact]
    public void ReportedDuration_IsUsedWhenTheServerNeverSawThePlayerLeave()
    {
        var (game, player) = CreateGameWithPlayer();
        game.StartPlaying(At(0));

        game.ReportPageVisible(player.Id, reportedAwaySeconds: 7.4, At(20));

        Summary(game).AwaySecondsThisQuestion.Should().Be(7);
    }

    [Fact]
    public void ReportedDuration_DoesNotRecountTimeADisconnectAlreadyCovered()
    {
        var (game, player) = CreateGameWithPlayer();
        game.StartPlaying(At(0));
        game.DisconnectPlayer(player.Id, "conn-1", At(5));
        game.SetPlayerConnection(player.Id, "conn-2", At(15)); // rejoin closes the away period: 10 s

        // The phone then reports its own 10 s measurement for the same absence
        game.ReportPageVisible(player.Id, reportedAwaySeconds: 10, At(15));

        Summary(game).AwaySecondsTotal.Should().Be(10);
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidReportedDuration_IsIgnored(double seconds)
    {
        var (game, player) = CreateGameWithPlayer();
        game.StartPlaying(At(0));

        game.ReportPageVisible(player.Id, seconds, At(20));

        Summary(game).AwaySecondsTotal.Should().Be(0);
    }

    [Fact]
    public void ReportedDuration_CannotExceedTheOpenWindow()
    {
        var (game, player) = CreateGameWithPlayer();
        game.StartPlaying(At(0));

        game.ReportPageVisible(player.Id, reportedAwaySeconds: 1_000_000, At(20));

        Summary(game).AwaySecondsTotal.Should().Be(20);
    }

    [Fact]
    public void TooManyReports_AreIgnored_ButComingBackStillEndsTheAwayPeriod()
    {
        var (game, player) = CreateGameWithPlayer();
        game.StartPlaying(At(0));
        for (var i = 0; i < LiveGame.MaxAwayReportsPerWindow; i++)
        {
            game.ReportPageVisible(player.Id, null, At(1));
        }

        game.ReportPageHidden(player.Id, At(2)); // over the limit: ignored
        Summary(game).IsAwayNow.Should().BeFalse();

        game.DisconnectPlayer(player.Id, "conn-1", At(3));
        game.ReportPageVisible(player.Id, null, At(8)); // over the limit, but closes the period
        Summary(game).IsAwayNow.Should().BeFalse();
        Summary(game).AwaySecondsTotal.Should().Be(5);
    }

    [Fact]
    public void Finish_CountsPlayersStillAway()
    {
        var (game, player) = CreateGameWithPlayer();
        game.StartPlaying(At(0));
        game.ReportPageHidden(player.Id, At(10));
        game.Finish(At(25));

        Summary(game).AwaySecondsTotal.Should().Be(15);
    }

    [Fact]
    public void Reports_ForUnknownPlayers_Fail()
    {
        var (game, _) = CreateGameWithPlayer();

        game.ReportPageHidden(Guid.NewGuid(), At(1)).IsFailure.Should().BeTrue();
        game.ReportPageVisible(Guid.NewGuid(), 3, At(2)).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void AwayTime_IsNeverPartOfPlayerOrPublicViews()
    {
        Type[] playerFacing =
        [
            typeof(LiveGamePlayerView),
            typeof(LiveGamePlayerResult),
            typeof(LiveGameLeaderboardEntry),
            typeof(LiveGameTeamScore),
            typeof(LiveGameInfoDto)
        ];

        foreach (var type in playerFacing)
        {
            type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(p => p.Name)
                .Should().NotContain(name => name.Contains("Away", StringComparison.OrdinalIgnoreCase), type.Name);
        }

        typeof(LiveGamePlayerSummary).GetProperty(nameof(LiveGamePlayerSummary.AwaySecondsTotal)).Should().NotBeNull();
    }
}
