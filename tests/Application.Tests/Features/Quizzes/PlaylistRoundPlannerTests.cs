using Application.Features.Quizzes;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Quizzes;

public sealed class PlaylistRoundPlannerTests
{
    private static string[] Ids(string prefix, int count) =>
        [.. Enumerable.Range(1, count).Select(i => $"{prefix}{i}")];

    [Theory]
    [InlineData(new[] { 20, 20, 20 }, 10, new[] { 4, 3, 3 })]
    [InlineData(new[] { 20, 20 }, 25, new[] { 13, 12 })]
    [InlineData(new[] { 2, 20, 20 }, 10, new[] { 2, 4, 4 })]
    [InlineData(new[] { 2, 3, 30 }, 25, new[] { 2, 3, 20 })]
    [InlineData(new[] { 3, 3, 3 }, 25, new[] { 3, 3, 3 })]
    [InlineData(new[] { 1, 1, 1 }, 2, new[] { 1, 1, 0 })]
    public void AllocateQuotas_SplitsBudgetFairlyAndRedistributesUnusedShare(int[] available, int budget, int[] expected)
    {
        PlaylistRoundPlanner.AllocateQuotas(available, budget).Should().Equal(expected);
    }

    [Fact]
    public void AllocateQuotas_NeverExceedsBudgetOrAvailability()
    {
        for (var budget = 0; budget <= 30; budget++)
        {
            var available = new[] { 5, 12, 1 };
            var quotas = PlaylistRoundPlanner.AllocateQuotas(available, budget);

            quotas.Sum().Should().Be(Math.Min(budget, available.Sum()));
            quotas.Zip(available).Should().OnlyContain(pair => pair.First <= pair.Second);
        }
    }

    [Fact]
    public void Plan_DedupesSharedTracksIntoTheFirstPlaylist()
    {
        var playlists = new[]
        {
            new PlaylistTracks("Rock", ["a", "b", "shared"]),
            new PlaylistTracks("Pop", ["shared", "c", "d"])
        };

        var rounds = PlaylistRoundPlanner.Plan(playlists, 25);

        rounds.Should().NotBeNull();
        rounds![0].Title.Should().Be("Rock");
        rounds[0].TrackIds.Should().BeEquivalentTo(["a", "b", "shared"]);
        rounds[1].Title.Should().Be("Pop");
        rounds[1].TrackIds.Should().BeEquivalentTo(["c", "d"]);
    }

    [Fact]
    public void Plan_SamplesEachPlaylistDownToItsQuota()
    {
        var playlists = new[]
        {
            new PlaylistTracks("A", Ids("a", 30)),
            new PlaylistTracks("B", Ids("b", 30)),
            new PlaylistTracks("C", Ids("c", 30))
        };

        var rounds = PlaylistRoundPlanner.Plan(playlists, 10)!;

        rounds.Select(r => r.TrackIds.Count).Should().Equal(4, 3, 3);
        rounds[0].TrackIds.Should().OnlyContain(id => id.StartsWith('a')).And.OnlyHaveUniqueItems();
        rounds[1].TrackIds.Should().OnlyContain(id => id.StartsWith('b'));
        rounds[2].TrackIds.Should().OnlyContain(id => id.StartsWith('c'));
    }

    [Fact]
    public void Plan_ReturnsNull_WhenAPlaylistHasNoUniqueTracks()
    {
        var playlists = new[]
        {
            new PlaylistTracks("A", ["x", "y"]),
            new PlaylistTracks("Same songs", ["y", "x"])
        };

        PlaylistRoundPlanner.Plan(playlists, 25).Should().BeNull();
    }
}
