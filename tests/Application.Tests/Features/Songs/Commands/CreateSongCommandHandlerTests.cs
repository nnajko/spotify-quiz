using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Songs.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Songs.Commands;

public sealed class CreateSongCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly ISpotifyApiService _spotifyApiService;
    private readonly CreateSongCommandHandler _handler;

    public CreateSongCommandHandlerTests()
    {
        _context = MockDbContext.Create();
        _spotifyApiService = Substitute.For<ISpotifyApiService>();

        _handler = new CreateSongCommandHandler(_context, _spotifyApiService);
    }

    [Fact]
    public async Task Handle_WhenSongAlreadyExists_ReturnsFailure()
    {
        // Arrange
        const string existingIdentifier = "existing-spotify-id";
        _context.Songs.Add(new Song
        {
            Identifier = existingIdentifier,
            Title = "Existing Song",
            Artist = "Existing Artist",
            Album = "Existing Album",
            Year = 2020
        });
        await _context.SaveChangesAsync();

        var command = new CreateSongCommand { Identifier = existingIdentifier };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(SongErrors.AlreadyExists);
    }

    [Fact]
    public async Task Handle_WhenSpotifyTrackNotFound_ReturnsFailure()
    {
        // Arrange
        const string identifier = "non-existing-spotify-id";
        var command = new CreateSongCommand { Identifier = identifier };

        _spotifyApiService.GetTrackAsync(identifier)
            .Returns(Result.Failure<Track>(SpotifyErrors.TrackNotFound));

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(SpotifyErrors.TrackNotFound);
    }

    [Fact]
    public async Task Handle_WhenValidIdentifier_CreatesSongWithSpotifyData()
    {
        // Arrange
        const string identifier = "valid-spotify-id";
        var command = new CreateSongCommand { Identifier = identifier };

        var track = new Track
        {
            Identifier = identifier,
            Title = "Test Song",
            Artist = "Test Artist",
            Album = "Test Album",
            Year = 2023
        };

        _spotifyApiService.GetTrackAsync(identifier)
            .Returns(Result.Success(track));

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Identifier.Should().Be(identifier);
        result.Value.Title.Should().Be(track.Title);
        result.Value.Artist.Should().Be(track.Artist);
        result.Value.Album.Should().Be(track.Album);
        result.Value.Year.Should().Be(track.Year);

        // Verify song was persisted with Spotify data and marked as unverified
        var savedSong = _context.Songs.FirstOrDefault(s => s.Identifier == identifier);
        savedSong.Should().NotBeNull();
        savedSong!.Title.Should().Be(track.Title);
        savedSong.Album.Should().Be(track.Album);
        savedSong.Year.Should().Be(track.Year);
        savedSong.IsOriginalReleaseVerified.Should().BeFalse();
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}