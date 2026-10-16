using Application.Common.MultipleChoice;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.MultipleChoice;

public sealed class PartyQuestionBuilderTests
{
    private static PartySong Song(string title, string artist) => new(Guid.NewGuid(), title, artist);

    private static readonly PartySong[] Playlist =
    [
        Song("Dancing Queen", "ABBA"),
        Song("Take On Me", "a-ha"),
        Song("Like a Prayer", "Madonna"),
        Song("Billie Jean", "Michael Jackson"),
        Song("Livin' on a Prayer", "Bon Jovi"),
        Song("Don't You (Forget About Me)", "Simple Minds"),
        Song("Sweet Dreams (Are Made of This)", "Eurythmics"),
        Song("The Final Countdown", "Europe")
    ];

    [Fact]
    public void Build_GivesEverySongFourDistinctOptionsWithTheRightOneIncluded()
    {
        var questions = PartyQuestionBuilder.Build(Playlist);

        questions.Should().HaveCount(Playlist.Length);
        foreach (var question in questions)
        {
            question.Choice.Options.Should().HaveCount(4).And.OnlyHaveUniqueItems();
            var song = Playlist.Single(s => s.QuestionId == question.QuestionId);
            question.Choice.CorrectOption.Should().Be(PartyQuestionBuilder.DisplayText(song, question.Prompt));
        }
    }

    [Fact]
    public void Build_AlternatesBetweenWhichSongAndWhichArtist()
    {
        var prompts = PartyQuestionBuilder.Build(Playlist).Select(q => q.Prompt).ToList();

        prompts.Should().Contain(PartyPrompt.Title).And.Contain(PartyPrompt.Artist);
        prompts[0].Should().Be(PartyPrompt.Title);
        prompts[1].Should().Be(PartyPrompt.Artist);
    }

    [Fact]
    public void Build_NeverOffersANearDuplicateOfTheRightAnswer()
    {
        var target = Song("Dancing Queen", "ABBA");
        PartySong[] songs =
        [
            target,
            Song("Dancing Queen - Live", "ABBA"),
            Song("Dancing Queen (2014 Remaster)", "ABBA"),
            Song("Waterloo", "ABBA"),
            Song("Mamma Mia", "ABBA"),
            Song("SOS", "ABBA"),
            Song("Fernando", "ABBA")
        ];

        var question = PartyQuestionBuilder.TryBuild(target, PartyPrompt.Title, songs);

        question.Should().NotBeNull();
        question!.Choice.Options.Count(o => o.Contains("Dancing Queen", StringComparison.Ordinal)).Should().Be(1);
    }

    [Fact]
    public void Build_FallsBackToTitleWhenEveryoneIsTheSameArtist()
    {
        PartySong[] songs =
        [
            Song("Waterloo", "ABBA"),
            Song("Mamma Mia", "ABBA"),
            Song("SOS", "ABBA"),
            Song("Fernando", "ABBA"),
            Song("Chiquitita", "ABBA")
        ];

        var questions = PartyQuestionBuilder.Build(songs);

        questions.Should().HaveCount(songs.Length);
        questions.Should().OnlyContain(q => q.Prompt == PartyPrompt.Title);
    }

    [Fact]
    public void Build_SkipsSongsWhenThereAreTooFewDifferentOptions()
    {
        PartySong[] songs = [Song("Waterloo", "ABBA"), Song("Mamma Mia", "ABBA"), Song("SOS", "ABBA")];

        PartyQuestionBuilder.Build(songs).Should().BeEmpty();
    }

    [Fact]
    public void Build_IsDeterministic()
    {
        var first = PartyQuestionBuilder.Build(Playlist);
        var second = PartyQuestionBuilder.Build(Playlist);

        second.Select(q => q.Choice.Options).Should().BeEquivalentTo(first.Select(q => q.Choice.Options), o => o.WithStrictOrdering());
    }

    [Fact]
    public void Build_PrefersWrongOptionsFromTheSameEra()
    {
        PartySong Dated(string title, string artist, int year) => new(Guid.NewGuid(), title, artist, year);
        var song = Dated("Take On Me", "a-ha", 1985);
        var pool = new[]
        {
            song,
            Dated("Like a Prayer", "Madonna", 1989),
            Dated("Billie Jean", "Michael Jackson", 1982),
            Dated("Jump", "Van Halen", 1984),
            Dated("Bad Guy", "Billie Eilish", 2019),
            Dated("Levels", "Avicii", 2011),
            Dated("Blinding Lights", "The Weeknd", 2020)
        };

        var question = PartyQuestionBuilder.TryBuild(song, PartyPrompt.Title, pool)!;

        question.Choice.Options.Should().BeEquivalentTo(["Take On Me", "Like a Prayer", "Billie Jean", "Jump"]);
    }

    [Theory]
    [InlineData(1985, 1981, 0)]
    [InlineData(1985, 1994, 1)]
    [InlineData(1985, 1999, 2)]
    [InlineData(1985, null, 2)]
    [InlineData(null, 1999, 0)]
    public void EraDistance_RanksSameDecadeThenNearbyYears(int? year, int? other, int expected) =>
        PartyQuestionBuilder.EraDistance(year, other).Should().Be(expected);
}
