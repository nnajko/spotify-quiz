using Application.Features.Moderation.Text;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Moderation;

public sealed class WordListMatcherTests
{
    private static readonly WordListMatcher Matcher = new(ModerationWordLists.Deny, ModerationWordLists.Allow);

    private static IReadOnlyList<WordListHit> Check(string text, IEnumerable<string>? songMetadata = null) =>
        Matcher.FindHits([new ModerationField("title", text)], songMetadata);

    [Theory]
    [InlineData("This quiz is fucking great")]
    [InlineData("F*ck this song")]
    [InlineData("f**king loud")]
    [InlineData("What a load of sh1t")]
    [InlineData("$h!t happens")]
    [InlineData("f u c k")]
    [InlineData("f.u.c.k")]
    [InlineData("fuuuuuck yeah")]
    [InlineData("FUCK")]
    [InlineData("fuсk")] // Cyrillic с
    [InlineData("a$$hole")]
    public void FindHits_FlagsObfuscatedEnglishProfanity(string text)
    {
        Check(text).Should().NotBeEmpty(because: $"'{text}' contains profanity");
    }

    [Theory]
    [InlineData("Vilken jävla låt")]
    [InlineData("Det här är skit")]
    [InlineData("hora")]
    [InlineData("Fy fan vad bra")]
    [InlineData("knullar")]
    public void FindHits_FlagsSwedishProfanity(string text)
    {
        Check(text).Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("n.a.z.i")]
    [InlineData("N A Z I")]
    [InlineData("1488")]
    [InlineData("14/88")]
    [InlineData("14 88 forever")]
    [InlineData("Sieg Heil")]
    [InlineData("siegheil")]
    [InlineData("white power")]
    [InlineData("WhitePower")]
    [InlineData("((( them )))")]
    [InlineData("Symbol 卐 here")]
    public void FindHits_FlagsHateCodesAndPhrases(string text)
    {
        Check(text).Should().NotBeEmpty();
        Check(text).Should().OnlyContain(h => h.Category == "hate");
    }

    [Theory]
    [InlineData("Scunthorpe United")]
    [InlineData("The assassin in the class")]
    [InlineData("A horror movie soundtrack")]
    [InlineData("Jag vill höra mer")]
    [InlineData("Mississippi blues")]
    [InlineData("Kukkonen is a Finnish name")]
    [InlineData("Released in 1988")]
    [InlineData("It peaked at number 88")]
    [InlineData("Charles Dickens and a cocktail")]
    [InlineData("Shiitake mushrooms")]
    [InlineData("Fanclub i Stockholm")]
    [InlineData("Negera påståendet")]
    [InlineData("A fitting answer")]
    [InlineData("Pakistan and Kashmir")]
    public void FindHits_DoesNotFlagInnocentWordsThatContainListedWords(string text)
    {
        Check(text).Should().BeEmpty();
    }

    [Fact]
    public void FindHits_IgnoresHitsInsideBuiltInAllowedPhrase()
    {
        Check("Pussy Riot is a band").Should().BeEmpty();
        Check("You pussy").Should().ContainSingle();
    }

    [Fact]
    public void FindHits_IgnoresHitsInsideCustomAllowedPhrase()
    {
        var matcher = new WordListMatcher(
            ModerationWordLists.Deny,
            [.. ModerationWordLists.Allow, new ModerationTermEntry("Fucked Up", "allow")]);

        matcher.FindHits([new ModerationField("answer", "Fucked Up")]).Should().BeEmpty();
        matcher.FindHits([new ModerationField("answer", "I fucked up")]).Should().BeEmpty();
        matcher.FindHits([new ModerationField("answer", "fucked again")]).Should().ContainSingle();
    }

    [Fact]
    public void FindHits_SupportsCustomDenyTermsAndPhrases()
    {
        var matcher = new WordListMatcher(
            [new ModerationTermEntry("badword", "custom"), new ModerationTermEntry("evil phrase", "custom"), new ModerationTermEntry("stem*", "custom")],
            []);

        matcher.FindHits([new ModerationField("f", "a b4dw0rd here")]).Should().ContainSingle(h => h.Term == "badword");
        matcher.FindHits([new ModerationField("f", "this is an Evil  Phrase")]).Should().ContainSingle(h => h.Term == "evil phrase");
        matcher.FindHits([new ModerationField("f", "stemming")]).Should().ContainSingle();
        matcher.FindHits([new ModerationField("f", "system")]).Should().BeEmpty();
    }

    [Fact]
    public void FindHits_ReportsFieldSnippetAndMatchedText()
    {
        var hits = Matcher.FindHits(
        [
            new ModerationField("title", "Clean title"),
            new ModerationField("sections[1].questions[2].answer", "The answer is shit, sorry")
        ]);

        var hit = hits.Should().ContainSingle().Subject;
        hit.Field.Should().Be("sections[1].questions[2].answer");
        hit.Matched.Should().Be("shit");
        hit.Snippet.Should().Contain("The answer is shit");
        hit.Category.Should().Be("profanity");
    }

    [Fact]
    public void FindHits_MarksHitsThatAlsoAppearInLinkedSongMetadata()
    {
        var hits = Check("Which artist sang Fuck You?", songMetadata: ["CeeLo Green", "Fuck You"]);

        hits.Should().ContainSingle().Which.InSongMetadata.Should().BeTrue();
        Check("fuck this quiz", songMetadata: ["ABBA", "Dancing Queen"])
            .Should().ContainSingle().Which.InSongMetadata.Should().BeFalse();
    }

    [Fact]
    public void BuiltInWordLists_AreEmbeddedAndNonEmpty()
    {
        ModerationWordLists.Deny.Should().HaveCountGreaterThan(100);
        ModerationWordLists.Deny.Select(t => t.Category).Distinct()
            .Should().BeEquivalentTo(["profanity", "slur", "hate"]);
        ModerationWordLists.Allow.Should().NotBeEmpty();
    }
}
