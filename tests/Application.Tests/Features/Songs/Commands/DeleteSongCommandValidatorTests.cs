using Application.Features.Songs.Commands;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Songs.Commands;

public sealed class DeleteSongCommandValidatorTests
{
    private readonly DeleteSongCommandValidator _validator = new();

    [Fact]
    public void Validate_WhenIdEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new DeleteSongCommand
        {
            Id = Guid.Empty
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Id" && e.ErrorMessage == "Song ID is required.");
    }

    [Fact]
    public void Validate_WhenIdValid_ShouldNotHaveValidationErrors()
    {
        // Arrange
        var command = new DeleteSongCommand
        {
            Id = Guid.NewGuid()
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }
}
