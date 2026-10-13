using Application.Common.Scoring;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Common.Scoring;

public sealed class FuzzyMatcherTests
{
    [Theory]
    [InlineData("The Beatles", "Beatles")]
    [InlineData("beatles", "The Beatles")]
    [InlineData("AC/DC", "acdc")]
    [InlineData("Guns N' Roses", "guns n roses")]
    [InlineData("Abba", "ABBA")]
    [InlineData("Metalica", "Metallica")] // one typo, ~89% similar
    public void IsArtistMatch_WhenCloseEnough_ReturnsTrue(string answer, string correct) =>
        FuzzyMatcher.IsArtistMatch(answer, correct).Should().BeTrue();

    [Theory]
    [InlineData("Queen", "Metallica")]
    [InlineData("", "Abba")]
    [InlineData(null, "Abba")]
    [InlineData("Abba", null)]
    public void IsArtistMatch_WhenDifferentOrEmpty_ReturnsFalse(string? answer, string? correct) =>
        FuzzyMatcher.IsArtistMatch(answer, correct).Should().BeFalse();

    [Theory]
    [InlineData("  Stockholm ", "stockholm", true)]
    [InlineData("Stockholm", "Stokholm", false)]
    [InlineData("", "x", false)]
    public void IsExactMatch_ComparesTrimmedCaseInsensitive(string answer, string correct, bool expected) =>
        FuzzyMatcher.IsExactMatch(answer, correct).Should().Be(expected);

    [Fact]
    public void NormalizeName_MirrorsFrontendSteps() =>
        FuzzyMatcher.NormalizeName("The  Rolling   Stones!").Should().Be("rolling stones");

    [Fact]
    public void SimilarityPercentage_RoundsHalfUpLikeJavaScript()
    {
        // "abcd" vs "abce": distance 1 of 4 => 75%.
        FuzzyMatcher.SimilarityPercentage("abcd", "abce").Should().Be(75);
        // 8 chars, distance 1 => 87.5% => JS Math.round gives 88.
        FuzzyMatcher.SimilarityPercentage("abcdefgh", "abcdefgx").Should().Be(88);
    }
}
