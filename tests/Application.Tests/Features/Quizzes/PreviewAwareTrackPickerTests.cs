using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Quizzes;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using NSubstitute;

using SharedKernel;

using Xunit;

namespace Application.Tests.Features.Quizzes;

public sealed class PreviewAwareTrackPickerTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly IPreviewLookupService _lookup = Substitute.For<IPreviewLookupService>();
    private readonly List<string> _lookedUp = [];

    public PreviewAwareTrackPickerTests()
    {
        // Tracks whose identifier starts with "p" have a preview available through the lookup.
        _lookup.LookupPreviewUrlAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var title = call.ArgAt<string>(2);
                lock (_lookedUp)
                {
                    _lookedUp.Add(title);
                }
                return Result.Success<string?>(title.StartsWith('p') ? $"https://preview/{title}" : null);
            });
    }

    private PreviewAwareTrackPicker CreatePicker() => new(_context, _lookup);

    private static Track CreateTrack(string id, string? previewUrl = null) => new()
    {
        Identifier = id,
        Title = id,
        Artist = "Artist",
        Album = "Album",
        Year = 2000,
        PreviewUrl = previewUrl
    };

    private static Track[] Tracks(string prefix, int count) =>
        [.. Enumerable.Range(1, count).Select(i => CreateTrack($"{prefix}{i}"))];

    [Fact]
    public async Task PickAsync_PrefersTracksWithPreviewsFromTheBuffer()
    {
        var candidates = Tracks("p", 5).Concat(Tracks("n", 5)).ToArray();

        var picked = await CreatePicker().PickAsync(candidates, 4);

        // Every track that was checked and has a preview is used before any without one.
        var previewsInBuffer = _lookedUp.Count(t => t.StartsWith('p'));
        picked.Should().HaveCount(4);
        picked.Count(t => t.Identifier.StartsWith('p')).Should().Be(Math.Min(4, previewsInBuffer));
    }

    [Fact]
    public async Task PickAsync_UsesTracksWithoutPreviewOnlyToReachTheCount()
    {
        var candidates = Tracks("n", 6);

        var picked = await CreatePicker().PickAsync(candidates, 3);

        picked.Should().HaveCount(3);
        picked.Select(t => t.Identifier).Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData(4, 20)]
    [InlineData(10, 40)]
    [InlineData(25, 100)]
    public async Task PickAsync_NeverExceedsCountOrLooksUpMoreThanTheBuffer(int count, int playlistSize)
    {
        var candidates = Tracks("n", playlistSize);

        var picked = await CreatePicker().PickAsync(candidates, count);

        picked.Should().HaveCount(count);
        _lookedUp.Count.Should().BeLessThanOrEqualTo((int)Math.Ceiling(count * PreviewAwareTrackPicker.BufferFactor));
    }

    [Fact]
    public async Task PickAsync_ReturnsAllTracksWithoutLookupsWhenThePlaylistIsSmallEnough()
    {
        var candidates = Tracks("n", 3);

        var picked = await CreatePicker().PickAsync(candidates, 5);

        picked.Should().HaveCount(3);
        _lookedUp.Should().BeEmpty();
    }

    [Fact]
    public async Task PickAsync_SkipsLookupsForSpotifyPreviewsAndStoredSongs()
    {
        _context.Songs.Add(new Song { Identifier = "stored", Title = "stored", Artist = "A", Album = "B", Year = 2000, PreviewUrl = "https://stored" });
        await _context.SaveChangesAsync();
        Track[] candidates = [CreateTrack("spotify", "https://spotify"), CreateTrack("stored"), CreateTrack("n1")];

        var picked = await CreatePicker().PickAsync(candidates, 2);

        picked.Select(t => t.Identifier).Should().BeEquivalentTo("spotify", "stored");
        _lookedUp.Should().Equal("n1");
    }

    [Fact]
    public async Task PickAsync_FallsBackToARandomPickWhenLookupsTimeOut()
    {
        _lookup.LookupPreviewUrlAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                await Task.Delay(TimeSpan.FromSeconds(10), call.ArgAt<CancellationToken>(3)).ConfigureAwait(false);
                return Result.Success<string?>("https://late");
            });
        var picker = new PreviewAwareTrackPicker(_context, _lookup) { LookupTimeout = TimeSpan.FromMilliseconds(50) };

        var picked = await picker.PickAsync(Tracks("n", 10), 4);

        picked.Should().HaveCount(4);
    }

    public void Dispose() => _context.Dispose();
}
