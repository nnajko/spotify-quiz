using System.Text.Json;

using Application.Common.MultipleChoice;
using Application.Features.LiveGames;

using FluentAssertions;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.LiveGames;

public sealed class LiveGameMultipleChoiceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 16, 20, 0, 0, TimeSpan.Zero);

    private static LiveGameQuestion Trivia(int section = 0)
    {
        var id = Guid.NewGuid();
        var choice = MultipleChoiceRules.Arrange(id, "Stockholm", ["Göteborg", "Malmö", "Uppsala"]);
        return new LiveGameQuestion(id, $"Round {section + 1}", "Vilken är Sveriges huvudstad?", "Stockholm", null, null, section, null, choice);
    }

    private static LiveGame CreateGame(IReadOnlyList<LiveGameQuestion> questions, LiveGameExtras? extras = null) =>
        new("MCQ234", Guid.NewGuid(), "Frågesport", Guid.NewGuid(), questions, null, null, [], T0, false, extras, LiveGameMode.Trivia);

    private static int Correct(LiveGame game, int index) => game.Questions[index].Choice!.CorrectIndex;

    private static int Wrong(LiveGame game, int index) => (Correct(game, index) + 1) % 4;

    [Theory]
    [InlineData(0, 20)]
    [InlineData(10, 15)]
    [InlineData(20, 10)]
    public void SubmitChoice_Correct_Gives10PlusSpeedBonusThatShrinksOver20Seconds(int seconds, int expected)
    {
        var game = CreateGame([Trivia()]);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.StartPlaying(T0);

        game.SubmitChoice(player.Id, Correct(game, 0), T0.AddSeconds(seconds)).IsSuccess.Should().BeTrue();
        game.Reveal(T0.AddSeconds(60));

        game.BuildPlayerView(player.Id)!.Result!.Points.Should().Be(expected);
    }

    [Fact]
    public void SubmitChoice_Wrong_GivesNothing()
    {
        var game = CreateGame([Trivia()]);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.StartPlaying(T0);

        game.SubmitChoice(player.Id, Wrong(game, 0), T0.AddSeconds(1));
        game.Reveal(T0.AddSeconds(5));

        var result = game.BuildPlayerView(player.Id)!.Result!;
        result.Points.Should().Be(0);
        result.AnswerCorrect.Should().BeFalse();
        result.YourChoice.Should().Be(Wrong(game, 0));
        result.CorrectOption.Should().Be(Correct(game, 0));
    }

    [Fact]
    public void SubmitChoice_WithoutSpeedBonus_IsAlways10()
    {
        var game = CreateGame([Trivia()], LiveGameExtras.None);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.StartPlaying(T0);

        game.SubmitChoice(player.Id, Correct(game, 0), T0);
        game.Reveal(T0.AddSeconds(5));

        game.BuildPlayerView(player.Id)!.Result!.Points.Should().Be(10);
    }

    [Fact]
    public void SubmitChoice_InTheFinalRound_CountsDouble()
    {
        var game = CreateGame([Trivia(0), Trivia(1)]);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.StartPlaying(T0);
        game.Next(T0.AddSeconds(30)); // reveal 1
        game.Next(T0.AddSeconds(31)); // standings
        game.Next(T0.AddSeconds(32)); // question 2 (final) opens

        game.SubmitChoice(player.Id, Correct(game, 1), T0.AddSeconds(32));
        game.Reveal(T0.AddSeconds(40));

        game.BuildPlayerView(player.Id)!.Result!.Points.Should().Be(40);
    }

    [Fact]
    public void SubmitChoice_LocksTheFirstAnswer()
    {
        var game = CreateGame([Trivia()]);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.StartPlaying(T0);

        game.SubmitChoice(player.Id, 0, T0).IsSuccess.Should().BeTrue();
        game.SubmitChoice(player.Id, 1, T0).ApplicationError.Should().Be(LiveGameErrors.AlreadyAnswered);
        game.BuildPlayerView(player.Id)!.YourChoice.Should().Be(0);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void SubmitChoice_OutOfRange_IsRejected(int option)
    {
        var game = CreateGame([Trivia()]);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.StartPlaying(T0);

        game.SubmitChoice(player.Id, option, T0).ApplicationError.Should().Be(LiveGameErrors.InvalidAnswer);
    }

    [Fact]
    public void TypedAnswer_OnAMultipleChoiceQuestion_IsRejected()
    {
        var game = CreateGame([Trivia()]);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.StartPlaying(T0);

        game.SubmitAnswer(player.Id, "x", "Stockholm", T0).ApplicationError.Should().Be(LiveGameErrors.InvalidAnswer);
    }

    [Fact]
    public void Views_NeverRevealTheCorrectOptionBeforeTheReveal()
    {
        var game = CreateGame([Trivia()]);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.StartPlaying(T0);
        game.SubmitChoice(player.Id, Correct(game, 0), T0);

        var playerView = game.BuildPlayerView(player.Id)!;
        playerView.Options.Should().HaveCount(4);
        playerView.Result.Should().BeNull();

        var hostView = game.BuildHostView();
        hostView.Options.Should().HaveCount(4);
        hostView.CorrectOption.Should().BeNull();
        hostView.OptionCounts.Should().BeNull();

        // Nothing in the serialized player view names the right answer while the question is open.
        var json = JsonSerializer.Serialize(playerView);
        json.Should().NotContain("\"CorrectOption\":0").And.NotContain("\"CorrectOption\":1")
            .And.NotContain("\"CorrectOption\":2").And.NotContain("\"CorrectOption\":3");
    }

    [Fact]
    public void HostView_AfterTheReveal_ShowsTheRightOptionAndHowManyPickedEach()
    {
        var game = CreateGame([Trivia()]);
        var anna = game.AddPlayer("Anna", null, T0).Value;
        var erik = game.AddPlayer("Erik", null, T0).Value;
        var sara = game.AddPlayer("Sara", null, T0).Value;
        game.StartPlaying(T0);
        game.SubmitChoice(anna.Id, Correct(game, 0), T0);
        game.SubmitChoice(erik.Id, Correct(game, 0), T0);
        game.SubmitChoice(sara.Id, Wrong(game, 0), T0);

        game.Reveal(T0.AddSeconds(10));
        var view = game.BuildHostView();

        view.CorrectOption.Should().Be(Correct(game, 0));
        view.OptionCounts![Correct(game, 0)].Should().Be(2);
        view.OptionCounts[Wrong(game, 0)].Should().Be(1);
        view.OptionCounts.Sum().Should().Be(3);
        view.Results.Single(r => r.PlayerId == sara.Id).Choice.Should().Be(Wrong(game, 0));
    }

    [Fact]
    public void MultipleChoiceQuestions_NeverHaveAYearStep()
    {
        var id = Guid.NewGuid();
        var choice = MultipleChoiceRules.Arrange(id, "Waterloo", ["SOS", "Fernando", "Mamma Mia"]);
        var party = new LiveGameQuestion(id, "Party", string.Empty, "Waterloo", "ABBA", "Waterloo", 0, 1974, choice, PartyPrompt.Title);
        var game = CreateGame([party]);

        game.HasYearStep(0).Should().BeFalse();
    }
}
