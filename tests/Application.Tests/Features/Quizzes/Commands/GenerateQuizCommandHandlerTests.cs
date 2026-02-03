using System.Collections.ObjectModel;

using Application.Abstractions.Interfaces;
using Application.Features.Quizzes.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using NSubstitute;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Quizzes.Commands;

public sealed class GenerateQuizCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly IJobTrigger _jobTrigger;
    private readonly GenerateQuizCommandHandler _handler;

    public GenerateQuizCommandHandlerTests()
    {
        _context = MockDbContext.Create();
        _jobTrigger = Substitute.For<IJobTrigger>();
        _handler = new GenerateQuizCommandHandler(_context, _jobTrigger);
    }

    [Fact]
    public async Task Handle_WhenLessThanTwoSongs_ReturnsFailure()
    {
        // Arrange
        var song = new Song
        {
            Identifier = "spotify-id-1",
            Title = "Song 1",
            Artist = "Artist 1",
            Album = "Album 1",
            Year = 2020
        };
        _context.Songs.Add(song);
        await _context.SaveChangesAsync().ConfigureAwait(false);

        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([song.Id])
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(QuizErrors.InsufficientSongs);
    }

    [Fact]
    public async Task Handle_WhenSongNotFound_ReturnsFailure()
    {
        // Arrange
        var existingSong = new Song
        {
            Identifier = "spotify-id-1",
            Title = "Song 1",
            Artist = "Artist 1",
            Album = "Album 1",
            Year = 2020
        };
        _context.Songs.Add(existingSong);
        await _context.SaveChangesAsync().ConfigureAwait(false);

        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([existingSong.Id, Guid.NewGuid()])
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(SongErrors.NotFound);
    }

    [Fact]
    public async Task Handle_WhenAllSongsExist_TriggersJobAndReturnsJobInstance()
    {
        // Arrange
        var song1 = new Song
        {
            Identifier = "spotify-id-1",
            Title = "Song 1",
            Artist = "Artist 1",
            Album = "Album 1",
            Year = 2020
        };
        var song2 = new Song
        {
            Identifier = "spotify-id-2",
            Title = "Song 2",
            Artist = "Artist 2",
            Album = "Album 2",
            Year = 2021
        };
        _context.Songs.AddRange(song1, song2);
        await _context.SaveChangesAsync().ConfigureAwait(false);

        _jobTrigger.TriggerGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Song[]>())
            .Returns("job-key-123");

        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([song1.Id, song2.Id])
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Identifier.Should().Be("job-key-123");
        await _jobTrigger.Received(1).TriggerGenerateQuizJob(Arg.Any<Guid>(), Arg.Any<Song[]>()).ConfigureAwait(false);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}