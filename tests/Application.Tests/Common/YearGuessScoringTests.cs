using Application.Common.Scoring;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Common;

public sealed class YearGuessScoringTests
{
    [Theory]
    [InlineData(1985, 1985, 3)]
    [InlineData(1983, 1985, 2)]
    [InlineData(1987, 1985, 2)]
    [InlineData(1980, 1985, 1)]
    [InlineData(1990, 1985, 1)]
    [InlineData(1991, 1985, 0)]
    public void Points_ByDistance(int guess, int year, int expected)
    {
        YearGuessScoring.Points(guess, year).Should().Be(expected);
    }

    [Fact]
    public void Points_ZeroWithoutGuessOrYear()
    {
        YearGuessScoring.Points(null, 1985).Should().Be(0);
        YearGuessScoring.Points(1985, null).Should().Be(0);
    }

    [Theory]
    [InlineData(1985, true, 1985)]
    [InlineData(1985, false, null)]
    [InlineData(0, true, null)]
    [InlineData(2031, true, null)]
    public void EligibleYear_NeedsACheckedPlausibleYear(int year, bool verified, int? expected)
    {
        YearGuessScoring.EligibleYear(year, verified, 2026).Should().Be(expected);
    }

    [Theory]
    [InlineData(1899, null)]
    [InlineData(1900, 1900)]
    [InlineData(2027, 2027)]
    [InlineData(2028, null)]
    public void Normalize_DropsOutOfRangeGuesses(int guess, int? expected)
    {
        YearGuessScoring.Normalize(guess, 2026).Should().Be(expected);
    }
}
