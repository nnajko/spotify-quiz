using Application.Features.Songs.Commands;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Songs.Commands;

public sealed class CreateSongCommandValidatorTests
{
    private readonly CreateSongCommandValidator _validator = new();

    [Fact]
    public void Validate_WhenIdentifierEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateSongCommand { Identifier = string.Empty };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.PropertyName == "Identifier");
        result.Errors.First().ErrorMessage.Should().Be("Spotify track identifier is required.");
    }

    [Fact]
    public void Validate_WhenIdentifierExceeds36Characters_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateSongCommand { Identifier = new string('x', 37) };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.PropertyName == "Identifier");
        result.Errors.First().ErrorMessage.Should().Be("Spotify track identifier must not exceed 36 characters.");
    }

    [Theory]
    [InlineData("abc123")]
    [InlineData("4iV5W9uYEdYUVa79Axb7Rh")]
    [InlineData("1234567890123456789012345678901234")]
    public void Validate_WhenIdentifierValid_ShouldNotHaveValidationErrors(string identifier)
    {
        // Arrange
        var command = new CreateSongCommand { Identifier = identifier };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }
}
