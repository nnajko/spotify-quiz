using Application.Features.Sections.Commands;

using Common.Tests.Fixtures;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Sections.Commands;

public sealed class CreateSectionCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly CreateSectionCommandHandler _handler;

    public CreateSectionCommandHandlerTests()
    {
        _context = MockDbContext.Create();
        _handler = new CreateSectionCommandHandler(_context);
    }

    [Fact]
    public async Task Handle_WhenValidCommand_CreatesSectionSuccessfully()
    {
        // Arrange
        var command = new CreateSectionCommand
        {
            Title = "80s Rock Trivia",
            Description = "Test your knowledge of classic 80s rock songs"
        };

        // Act
        var result = await _handler.Handle(command).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Title.Should().Be(command.Title);
        result.Value.Description.Should().Be(command.Description);

        // Verify section was persisted
        var savedSection = _context.Sections.FirstOrDefault(s => s.Title == command.Title);
        savedSection.Should().NotBeNull();
        savedSection!.Description.Should().Be(command.Description);
    }

    [Fact]
    public async Task Handle_WhenCreatingMultipleSections_EachHasUniqueId()
    {
        // Arrange
        var command1 = new CreateSectionCommand
        {
            Title = "Section 1",
            Description = "First section"
        };

        var command2 = new CreateSectionCommand
        {
            Title = "Section 2",
            Description = "Second section"
        };

        // Act
        var result1 = await _handler.Handle(command1).ConfigureAwait(false);
        var result2 = await _handler.Handle(command2).ConfigureAwait(false);

        // Assert
        result1.Value.Id.Should().NotBe(result2.Value.Id);
        _context.Sections.Count().Should().Be(2);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}