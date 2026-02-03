using Application.Features.Songs.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Songs.Commands;

public sealed class DeleteSongCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly DeleteSongCommandHandler _handler;

    public DeleteSongCommandHandlerTests()
    {
        _context = MockDbContext.Create();
        _handler = new DeleteSongCommandHandler(_context);
    }

    [Fact]
    public async Task Handle_WhenSongNotFound_ReturnsFailure()
    {
        // Arrange
        var command = new DeleteSongCommand
        {
            Id = Guid.NewGuid()
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(SongErrors.NotFound);
    }

    [Fact]
    public async Task Handle_WhenSongHasQuestions_ReturnsFailure()
    {
        // Arrange
        var song = new Song
        {
            Identifier = "spotify-id",
            Title = "Test Song",
            Artist = "Test Artist",
            Album = "Test Album",
            Year = 2020
        };
        _context.Songs.Add(song);
        await _context.SaveChangesAsync().ConfigureAwait(false);

        var question = new Question
        {
            SongId = song.Id,
            SongQuestion = "Test question?",
            SongAnswer = "Test answer"
        };
        _context.Questions.Add(question);
        await _context.SaveChangesAsync().ConfigureAwait(false);

        var command = new DeleteSongCommand
        {
            Id = song.Id
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Code.Should().Be("Song.InUse");
    }

    [Fact]
    public async Task Handle_WhenSongExistsAndHasNoQuestions_DeletesSongSuccessfully()
    {
        // Arrange
        var song = new Song
        {
            Identifier = "spotify-id",
            Title = "Test Song",
            Artist = "Test Artist",
            Album = "Test Album",
            Year = 2020
        };
        _context.Songs.Add(song);
        await _context.SaveChangesAsync().ConfigureAwait(false);

        var command = new DeleteSongCommand
        {
            Id = song.Id
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();

        // Verify song was deleted
        var deletedSong = _context.Songs.FirstOrDefault(s => s.Id == song.Id);
        deletedSong.Should().BeNull();
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}