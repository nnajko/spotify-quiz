using Application.Features.Songs.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Songs.Commands;

public sealed class UpdateSongCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly UpdateSongCommandHandler _handler;

    public UpdateSongCommandHandlerTests()
    {
        _context = MockDbContext.Create();
        _handler = new UpdateSongCommandHandler(_context);
    }

    [Fact]
    public async Task Handle_WhenSongNotFound_ReturnsFailure()
    {
        // Arrange
        var command = new UpdateSongCommand
        {
            Id = Guid.NewGuid(),
            Title = "New Title",
            Artist = "New Artist",
            Album = "New Album",
            Year = 2023
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(SongErrors.NotFound);
    }

    [Fact]
    public async Task Handle_WhenSongExists_UpdatesSongSuccessfully()
    {
        // Arrange
        var song = new Song
        {
            Identifier = "spotify-id",
            Title = "Original Title",
            Artist = "Original Artist",
            Album = "Original Album",
            Year = 2020
        };
        _context.Songs.Add(song);
        await _context.SaveChangesAsync().ConfigureAwait(false);

        var command = new UpdateSongCommand
        {
            Id = song.Id,
            Title = "Updated Title",
            Artist = "Updated Artist",
            Album = "Updated Album",
            Year = 2023
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Title.Should().Be(command.Title);
        result.Value.Artist.Should().Be(command.Artist);
        result.Value.Album.Should().Be(command.Album);
        result.Value.Year.Should().Be(command.Year);
        result.Value.Identifier.Should().Be(song.Identifier); // Identifier should not change
    }

    [Fact]
    public async Task Handle_WhenUpdatingSong_PreservesIdentifier()
    {
        // Arrange
        var originalIdentifier = "original-spotify-id";
        var song = new Song
        {
            Identifier = originalIdentifier,
            Title = "Original Title",
            Artist = "Original Artist",
            Album = "Original Album",
            Year = 2020
        };
        _context.Songs.Add(song);
        await _context.SaveChangesAsync().ConfigureAwait(false);

        var command = new UpdateSongCommand
        {
            Id = song.Id,
            Title = "Updated Title",
            Artist = "Updated Artist",
            Album = "Updated Album",
            Year = 2023
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.Value.Identifier.Should().Be(originalIdentifier);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}