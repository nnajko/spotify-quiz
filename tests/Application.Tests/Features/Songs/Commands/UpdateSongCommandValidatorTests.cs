using Application.Features.Songs.Commands;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Songs.Commands;

public sealed class UpdateSongCommandValidatorTests
{
    private readonly UpdateSongCommandValidator _validator = new();

    [Fact]
    public void Validate_WhenIdEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new UpdateSongCommand
        {
            Id = Guid.Empty,
            Title = "Valid Title",
            Artist = "Valid Artist",
            Album = "Valid Album",
            Year = 2020
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Id" && e.ErrorMessage == "Song ID is required.");
    }

    [Fact]
    public void Validate_WhenTitleEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new UpdateSongCommand
        {
            Id = Guid.NewGuid(),
            Title = string.Empty,
            Artist = "Valid Artist",
            Album = "Valid Album",
            Year = 2020
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Title" && e.ErrorMessage == "Title is required.");
    }

    [Fact]
    public void Validate_WhenTitleExceeds100Characters_ShouldHaveValidationError()
    {
        // Arrange
        var command = new UpdateSongCommand
        {
            Id = Guid.NewGuid(),
            Title = new string('a', 101),
            Artist = "Valid Artist",
            Album = "Valid Album",
            Year = 2020
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Title" && e.ErrorMessage == "Title must not exceed 100 characters.");
    }

    [Fact]
    public void Validate_WhenArtistEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new UpdateSongCommand
        {
            Id = Guid.NewGuid(),
            Title = "Valid Title",
            Artist = string.Empty,
            Album = "Valid Album",
            Year = 2020
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Artist" && e.ErrorMessage == "Artist is required.");
    }

    [Fact]
    public void Validate_WhenYearBefore1900_ShouldHaveValidationError()
    {
        // Arrange
        var command = new UpdateSongCommand
        {
            Id = Guid.NewGuid(),
            Title = "Valid Title",
            Artist = "Valid Artist",
            Album = "Valid Album",
            Year = 1899
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Year" && e.ErrorMessage == "Year must be after 1900.");
    }

    [Fact]
    public void Validate_WhenYearInFuture_ShouldHaveValidationError()
    {
        // Arrange
        var command = new UpdateSongCommand
        {
            Id = Guid.NewGuid(),
            Title = "Valid Title",
            Artist = "Valid Artist",
            Album = "Valid Album",
            Year = DateTime.UtcNow.Year + 2
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Year" && e.ErrorMessage == "Year cannot be in the future.");
    }

    [Fact]
    public void Validate_WhenAllFieldsValid_ShouldNotHaveValidationErrors()
    {
        // Arrange
        var command = new UpdateSongCommand
        {
            Id = Guid.NewGuid(),
            Title = "Valid Title",
            Artist = "Valid Artist",
            Album = "Valid Album",
            Year = 2020
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }
}
