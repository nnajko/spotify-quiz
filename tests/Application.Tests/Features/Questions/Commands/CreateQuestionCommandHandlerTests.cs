using Application.Features.Questions.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Questions.Commands;

public sealed class CreateQuestionCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly CreateQuestionCommandHandler _handler;

    public CreateQuestionCommandHandlerTests()
    {
        _context = MockDbContext.Create();
        _handler = new CreateQuestionCommandHandler(_context);
    }

    [Fact]
    public async Task Handle_WhenSongDoesNotExist_ReturnsFailure()
    {
        // Arrange
        var command = new CreateQuestionCommand
        {
            SongId = Guid.NewGuid(),
            Question = "What year was this song released?",
            Answer = "2020"
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(SongErrors.NotFound);
    }

    [Fact]
    public async Task Handle_WhenSongExists_CreatesQuestionSuccessfully()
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

        var command = new CreateQuestionCommand
        {
            SongId = song.Id,
            Question = "What year was this song released?",
            Answer = "2020"
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Question.Should().Be(command.Question);
        result.Value.Answer.Should().Be(command.Answer);
        result.Value.SongId.Should().Be(song.Id);

        // Verify question was persisted
        var savedQuestion = _context.Questions.FirstOrDefault(q => q.SongId == song.Id);
        savedQuestion.Should().NotBeNull();
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}