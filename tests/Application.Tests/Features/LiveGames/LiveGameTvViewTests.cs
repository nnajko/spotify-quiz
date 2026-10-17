using Application.Common.MultipleChoice;
using Application.Features.LiveGames;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.LiveGames;

public sealed class LiveGameTvViewTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 16, 20, 0, 0, TimeSpan.Zero);

    private static LiveGameQuestion PartyQuestion()
    {
        var id = Guid.NewGuid();
        var choice = MultipleChoiceRules.Arrange(id, "Dancing Queen", ["Waterloo", "Mamma Mia", "SOS"]);
        return new LiveGameQuestion(id, "Uppvärmning", string.Empty, "Dancing Queen", "ABBA", "Dancing Queen",
            0, null, choice, PartyPrompt.Title, "https://audio.example/dancing-queen.m4a");
    }

    private static LiveGameQuestion ClassicQuestion() =>
        new(Guid.NewGuid(), "Allsång", "Vilken stad nämns?", "Stockholm", "Veronica Maggio", "Jag kommer",
            0, null, null, null, "https://audio.example/jag-kommer.m4a");

    private static LiveGame CreateGame(LiveGameQuestion question, LiveGameMode mode) =>
        new("TVVIEW", Guid.NewGuid(), "Svenska hits", Guid.NewGuid(), [question], null, null, [], T0, false, null, mode);

    [Fact]
    public void OpenPartyQuestion_ShowsOptionsAndClipButNeverTheAnswer()
    {
        var game = CreateGame(PartyQuestion(), LiveGameMode.Party);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.StartPlaying(T0);
        game.SubmitChoice(player.Id, 0, T0.AddSeconds(2));

        var view = game.BuildTvView(T0.AddSeconds(5));

        view.Phase.Should().Be(LiveGamePhase.Question);
        view.Options.Should().HaveCount(4);
        view.PreviewUrl.Should().Be("https://audio.example/dancing-queen.m4a");
        view.SecondsLeft.Should().Be(25, "a party question stays open for the 30-second clip");
        view.AnsweredCount.Should().Be(1);
        view.CorrectOption.Should().BeNull();
        view.OptionCounts.Should().BeNull();
        view.CorrectAnswer.Should().BeNull();
        view.CorrectArtist.Should().BeNull();
        view.SongTitle.Should().BeNull();
        view.Results.Should().BeEmpty();
    }

    [Fact]
    public void OpenClassicQuestion_HidesArtistAndAnswerUntilTheReveal()
    {
        var game = CreateGame(ClassicQuestion(), LiveGameMode.Classic);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.StartPlaying(T0);
        game.SubmitAnswer(player.Id, "Veronica Maggio", "Stockholm", T0.AddSeconds(3));

        var open = game.BuildTvView(T0.AddSeconds(4));
        open.QuestionText.Should().Be("Vilken stad nämns?");
        open.CorrectArtist.Should().BeNull();
        open.CorrectAnswer.Should().BeNull();
        open.SongTitle.Should().BeNull();
        open.Results.Should().BeEmpty();
        open.SecondsLeft.Should().BeNull();

        game.Reveal(T0.AddSeconds(10));
        var revealed = game.BuildTvView(T0.AddSeconds(11));
        revealed.CorrectArtist.Should().Be("Veronica Maggio");
        revealed.CorrectAnswer.Should().Be("Stockholm");
        revealed.SongTitle.Should().Be("Jag kommer");
        revealed.Results.Should().ContainSingle(r => r.Nickname == "Anna" && r.ArtistCorrect && r.AnswerCorrect);
    }

    [Fact]
    public void RevealedPartyQuestion_MarksTheRightOptionAndCountsAnswers()
    {
        var game = CreateGame(PartyQuestion(), LiveGameMode.Party);
        var player = game.AddPlayer("Anna", null, T0).Value;
        game.StartPlaying(T0);
        var correct = game.Questions[0].Choice!.CorrectIndex;
        game.SubmitChoice(player.Id, correct, T0.AddSeconds(2));
        game.Reveal(T0.AddSeconds(5));

        var view = game.BuildTvView(T0.AddSeconds(6));

        view.CorrectOption.Should().Be(correct);
        view.OptionCounts![correct].Should().Be(1);
        view.SongTitle.Should().Be("Dancing Queen");
    }

    [Fact]
    public void TvView_NeverCarriesHostOnlyFields()
    {
        // Time away and player keys are host-only; the TV is a public, unauthenticated screen.
        var forbidden = new[] { "Away", "Key", "HostKey", "ConnectionId" };
        var types = new[] { typeof(LiveGameTvView), typeof(LiveGameTvPlayer), typeof(LiveGameTvAnswer) };

        foreach (var type in types)
        {
            type.GetProperties().Select(p => p.Name)
                .Should().NotContain(name => forbidden.Any(f => name.Contains(f, StringComparison.Ordinal)), type.Name);
        }
    }
}
