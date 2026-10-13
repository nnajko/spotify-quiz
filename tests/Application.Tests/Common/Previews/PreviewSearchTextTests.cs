using Application.Common.Previews;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Common.Previews;

public sealed class PreviewSearchTextTests
{
    [Theory]
    [InlineData("Bohemian Rhapsody - Remastered 2011", "Bohemian Rhapsody")]
    [InlineData("Hey Jude - 2015 Remaster", "Hey Jude")]
    [InlineData("Dancing Queen (Remastered)", "Dancing Queen")]
    [InlineData("Imagine (2010 Remaster)", "Imagine")]
    [InlineData("Wake Me Up - Radio Edit", "Wake Me Up")]
    [InlineData("Show Me Love (Radio Edit)", "Show Me Love")]
    [InlineData("Heroes - Single Version", "Heroes")]
    [InlineData("Help! - Mono", "Help!")]
    [InlineData("Under Pressure - Live", "Under Pressure")]
    [InlineData("Bohemian Rhapsody (Live at Wembley '86)", "Bohemian Rhapsody")]
    [InlineData("Lean On (feat. MØ & DJ Snake)", "Lean On")]
    [InlineData("Stay [feat. Justin Bieber]", "Stay")]
    [InlineData("Shallow (with Bradley Cooper)", "Shallow")]
    [InlineData("Danger Zone - From \"Top Gun\" Original Soundtrack", "Danger Zone")]
    [InlineData("Levels - Original Mix", "Levels")]
    [InlineData("Känn ingen sorg för mig Göteborg - Remastered", "Känn ingen sorg för mig Göteborg")]
    public void CleanTitle_RemovesVersionInfo(string title, string expected) =>
        PreviewSearchText.CleanTitle(title).Should().Be(expected);

    [Theory]
    [InlineData("(I Can't Get No) Satisfaction")]
    [InlineData("Ob-La-Di, Ob-La-Da")]
    [InlineData("Dancing With Myself")]
    [InlineData("Jag kommer")]
    [InlineData("Mix Tape - Part 2")]
    public void CleanTitle_KeepsTitlesWithoutVersionInfo(string title) =>
        PreviewSearchText.CleanTitle(title).Should().Be(title);

    [Theory]
    [InlineData("Avicii, Aloe Blacc", "Avicii")]
    [InlineData("Daft Punk, Pharrell Williams, Nile Rodgers", "Daft Punk")]
    [InlineData("Major Lazer feat. MØ", "Major Lazer")]
    [InlineData("Håkan Hellström", "Håkan Hellström")]
    public void PrimaryArtist_UsesTheFirstArtist(string artist, string expected) =>
        PreviewSearchText.PrimaryArtist(artist).Should().Be(expected);

    [Theory]
    [InlineData("Queen", "Bohemian Rhapsody - Remastered 2011", "Queen", "Bohemian Rhapsody")]
    [InlineData("Avicii, Aloe Blacc", "Wake Me Up", "Avicii", "Wake Me Up")]
    [InlineData("Avicii", "Wake Me Up - Radio Edit", "Avicii & Aloe Blacc", "Wake Me Up (Radio Edit)")]
    [InlineData("Håkan Hellström", "Känn ingen sorg för mig Göteborg", "Håkan Hellström", "Känn ingen sorg för mig Göteborg")]
    [InlineData("Veronica Maggio", "Jag kommer", "Veronica Maggio", "Jag Kommer")]
    [InlineData("The Beatles", "Hey Jude", "Beatles", "Hey Jude (Remastered 2015)")]
    [InlineData("David Bowie", "Heroes - 2017 Remaster", "David Bowie", "\"Heroes\" (2017 Remaster)")]
    [InlineData("The Rolling Stones", "(I Can't Get No) Satisfaction - Mono Version", "The Rolling Stones", "(I Can’t Get No) Satisfaction")]
    public void IsSameSong_AcceptsTheSameSong(string queryArtist, string queryTitle, string resultArtist, string resultTitle) =>
        PreviewSearchText.IsSameSong(queryArtist, queryTitle, resultArtist, resultTitle).Should().BeTrue();

    [Theory]
    [InlineData("Queen", "Bohemian Rhapsody", "Panic! At The Disco", "Bohemian Rhapsody")]
    [InlineData("Robyn", "Dancing On My Own", "Calum Scott", "Dancing On My Own")]
    [InlineData("Kent", "Musik non stop", "Kent", "Max 500")]
    [InlineData("Veronica Maggio", "Jag kommer", "Veronica Maggio", "Jag har inte varit på stan")]
    [InlineData("ABBA", "Dancing Queen", null, "Dancing Queen")]
    public void IsSameSong_RejectsOtherSongs(string queryArtist, string queryTitle, string? resultArtist, string resultTitle) =>
        PreviewSearchText.IsSameSong(queryArtist, queryTitle, resultArtist, resultTitle).Should().BeFalse();
}
