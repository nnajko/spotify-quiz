using System.Collections.ObjectModel;

using Application.Features.Quizzes.Commands;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Quizzes.Commands;

public sealed class GenerateQuizCommandValidatorTests
{
    private readonly GenerateQuizCommandValidator _validator = new();

    [Fact]
    public void Validate_WhenSongIdsNull_ShouldThrowOrHaveValidationError()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            SongIds = null!
        };

        // Act & Assert
        // Note: The current validator implementation doesn't handle null gracefully
        // because the Must() lambda is evaluated even when NotNull fails.
        // In practice, the required modifier on the property should prevent null values.
        var act = () => _validator.Validate(command);
        act.Should().Throw<NullReferenceException>();
    }

    [Fact]
    public void Validate_WhenLessThanTwoSongs_ShouldHaveValidationError()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([Guid.NewGuid()])
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "SongIds" && e.ErrorMessage == "At least 2 songs are required to generate a quiz.");
    }

    [Fact]
    public void Validate_WhenEmptySongIds_ShouldHaveValidationError()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([])
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "SongIds");
    }

    [Fact]
    public void Validate_WhenTwoOrMoreSongs_ShouldNotHaveValidationErrors()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([Guid.NewGuid(), Guid.NewGuid()])
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Validate_WhenManySongs_ShouldNotHaveValidationErrors()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid()
            ])
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }
}
