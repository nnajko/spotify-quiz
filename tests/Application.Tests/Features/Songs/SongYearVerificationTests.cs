using Application.Common.Models;
using Application.Common.Scoring;
using Application.Features.Songs.YearVerification;

using Domain.Entities;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Songs;

public sealed class SongYearVerificationTests
{
    private static readonly DateTime Now = new(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc);

    private static Song NewSong(int spotifyYear) => new()
    {
        Identifier = Guid.NewGuid().ToString("N")[..22],
        Artist = "ABBA",
        Title = "Dancing Queen",
        Album = "Gold: Greatest Hits",
        Year = spotifyYear
    };

    private static BatchSongInformationItem Info(Song song, int year, string confidence) => new()
    {
        Id = song.Id.ToString(),
        Album = "Arrival",
        ReleaseDate = year,
        Confidence = confidence
    };

    [Fact]
    public void Apply_HighConfidenceEarlierYear_IsReliable()
    {
        var song = NewSong(1992);

        SongYearVerification.Apply(song, Info(song, 1976, "high"), Now);

        song.Year.Should().Be(1976);
        song.Album.Should().Be("Arrival");
        song.IsYearReliable.Should().BeTrue();
        song.IsOriginalReleaseVerified.Should().BeTrue();
        song.YearCheckedOnUtc.Should().Be(Now);
        YearGuessScoring.EligibleYear(song.Year, song.IsYearReliable, Now.Year).Should().Be(1976);
    }

    [Theory]
    [InlineData("medium")]
    [InlineData("low")]
    [InlineData("")]
    public void Apply_NotHighConfidence_KeepsYearButNotReliable(string confidence)
    {
        var song = NewSong(1992);

        SongYearVerification.Apply(song, Info(song, 1976, confidence), Now);

        song.Year.Should().Be(1976);
        song.IsYearReliable.Should().BeFalse();
        song.YearCheckedOnUtc.Should().Be(Now, "the song was checked; it just stays without a year step");
        YearGuessScoring.EligibleYear(song.Year, song.IsYearReliable, Now.Year).Should().BeNull();
    }

    [Fact]
    public void Apply_AiYearLaterThanSpotifyYear_IsNotReliable()
    {
        // An original release can't come after the album year we already have.
        var song = NewSong(1976);

        SongYearVerification.Apply(song, Info(song, 1992, "high"), Now);

        song.IsYearReliable.Should().BeFalse();
    }

    [Fact]
    public void Apply_NoAiAnswer_KeepsSpotifyDataAndIsNotReliable()
    {
        var song = NewSong(2011);

        SongYearVerification.Apply(song, null, Now);

        song.Year.Should().Be(2011);
        song.Album.Should().Be("Gold: Greatest Hits");
        song.IsYearReliable.Should().BeFalse();
        song.IsOriginalReleaseVerified.Should().BeTrue();
    }

    [Theory]
    [InlineData(1899)]
    [InlineData(2027)]
    public void Apply_ImplausibleYear_IsIgnored(int year)
    {
        var song = NewSong(2011);

        SongYearVerification.Apply(song, Info(song, year, "high"), Now);

        song.Year.Should().Be(2011);
        song.IsYearReliable.Should().BeFalse();
    }

    [Fact]
    public void MarkLookupFailed_LeavesSongForRecheck()
    {
        var song = NewSong(2011);
        song.IsYearReliable = true;
        song.YearCheckedOnUtc = Now;

        SongYearVerification.MarkLookupFailed(song);

        song.IsOriginalReleaseVerified.Should().BeTrue();
        song.IsYearReliable.Should().BeFalse();
        song.YearCheckedOnUtc.Should().BeNull();
    }

    [Fact]
    public void ToLookup_SkipsInvalidAndDuplicateIds()
    {
        var song = NewSong(1992);
        var first = Info(song, 1976, "high");
        var duplicate = Info(song, 1980, "high");
        var invalid = first with { Id = "not-a-guid" };

        var lookup = SongYearVerification.ToLookup([first, duplicate, invalid]);

        lookup.Should().ContainSingle();
        lookup[song.Id].ReleaseDate.Should().Be(1976);
    }
}
