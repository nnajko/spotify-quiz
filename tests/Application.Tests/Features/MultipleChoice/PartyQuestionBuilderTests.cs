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

        var question = PartyQuestionBuilder.TryBuild(target, PartyPrompt.Title, songs)?.Question;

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

        var question = PartyQuestionBuilder.TryBuild(song, PartyPrompt.Title, pool)!.Question;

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

    // ──────────────────────────────────────────────
    // Language balance: a lone Swedish option gives the answer away
    // ──────────────────────────────────────────────

    private static PartySong Isrc(string title, string artist, string isrc) => new(Guid.NewGuid(), title, artist, null, isrc);

    private static readonly PartySong[] MixedPool =
    [
        Song("Dancing Queen", "ABBA"),
        Song("Billie Jean", "Michael Jackson"),
        Song("Like a Prayer", "Madonna"),
        Song("Levels", "Avicii"),
        Song("Jag kommer", "Veronica Maggio"),
        Song("Sommaren är kort", "Tomas Ledin"),
        Song("Det är vi som är dom", "Lars Winnerbäck"),
        Song("Hon har ett sätt", "Gyllene Tider")
    ];

    [Fact]
    public void SwedishTitle_GetsSwedishWrongOptions()
    {
        var target = MixedPool[4]; // Jag kommer

        var question = PartyQuestionBuilder.TryBuild(target, PartyPrompt.Title, MixedPool)!;

        question.GivesAway.Should().BeFalse();
        question.Question.Choice.Options.Should().OnlyContain(o => SongLanguage.IsSwedishTitle(o));
    }

    [Fact]
    public void EnglishTitle_GetsEnglishWrongOptions()
    {
        var target = MixedPool[1]; // Billie Jean

        var question = PartyQuestionBuilder.TryBuild(target, PartyPrompt.Title, MixedPool)!;

        question.Question.Choice.Options.Should().OnlyContain(o => !SongLanguage.IsSwedishTitle(o));
    }

    [Fact]
    public void FewSameLanguageSongs_NeverLeaveTheAnswerAsTheOnlyOneOfItsLanguage()
    {
        PartySong[] pool =
        [
            Song("Jag kommer", "Veronica Maggio"),
            Song("Sommaren är kort", "Tomas Ledin"),
            Song("Billie Jean", "Michael Jackson"),
            Song("Like a Prayer", "Madonna"),
            Song("Levels", "Avicii"),
            Song("Jump", "Van Halen")
        ];

        var options = PartyQuestionBuilder.TryBuild(pool[0], PartyPrompt.Title, pool)!.Question.Choice.Options;

        options.Count(o => SongLanguage.IsSwedishTitle(o)).Should().BeGreaterThan(1);
    }

    [Fact]
    public void OnlySwedishSongInThePool_IsFlaggedAsAGiveaway_AndBuildPrefersTheOtherPrompt()
    {
        PartySong[] pool =
        [
            Isrc("Jag kommer", "Veronica Maggio", "SE1234500001"),
            Isrc("Billie Jean", "Michael Jackson", "SE1234500002"),
            Isrc("Like a Prayer", "Madonna", "SE1234500003"),
            Isrc("Levels", "Avicii", "SE1234500004"),
            Isrc("Jump", "Van Halen", "SE1234500005")
        ];

        PartyQuestionBuilder.TryBuild(pool[0], PartyPrompt.Title, pool)!.GivesAway.Should().BeTrue();

        // Every artist counts as Swedish here (ISRC SE), so "Vilken artist?" is balanced and wins
        var built = PartyQuestionBuilder.Build(pool);
        built.First(q => q.QuestionId == pool[0].QuestionId).Prompt.Should().Be(PartyPrompt.Artist);
    }

    [Theory]
    [InlineData("Avicii", "SE5BU1300001", true)]
    [InlineData("Lars Winnerbäck", null, true)]
    [InlineData("Madonna", "USWB10000001", false)]
    [InlineData("Madonna", null, false)]
    public void SwedishArtist_FromIsrcCountryOrLetters(string artist, string? isrc, bool expected) =>
        SongLanguage.IsSwedishArtist(artist, isrc).Should().Be(expected);

    [Theory]
    [InlineData("Jag kommer", true)]
    [InlineData("Sommaren är kort", true)]
    [InlineData("Det är vi som är dom", true)]
    [InlineData("Billie Jean", false)]
    [InlineData("Minute by Minute", false)]
    [InlineData("Dancing Queen", false)]
    public void SwedishTitle_FromLettersOrCommonWords(string title, bool expected) =>
        SongLanguage.IsSwedishTitle(title).Should().Be(expected);
}
