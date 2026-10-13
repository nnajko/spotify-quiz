using System.Collections.ObjectModel;

using Application.Features.Quizzes.Commands;

using Domain.Enums;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Quizzes.Commands;

public sealed class GenerateQuizCommandValidatorTests
{
    private readonly GenerateQuizCommandValidator _validator = new();

    [Fact]
    public void Style_DefaultsToClassic()
    {
        new GenerateQuizCommand().Style.Should().Be(QuizStyle.Classic);
    }

    [Theory]
    [InlineData(QuizStyle.Festive)]
    [InlineData(QuizStyle.Classic)]
    [InlineData(QuizStyle.Nerdy)]
    public void Validate_WithKnownStyle_IsValid(QuizStyle style)
    {
        var command = new GenerateQuizCommand { PlaylistUrl = "https://open.spotify.com/playlist/37i9dQZF1DXcBWIGoYBM5M", Style = style };

        _validator.Validate(command).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_WithUnknownStyle_ShouldHaveValidationError()
    {
        var command = new GenerateQuizCommand { PlaylistUrl = "https://open.spotify.com/playlist/37i9dQZF1DXcBWIGoYBM5M", Style = (QuizStyle)99 };

        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(GenerateQuizCommand.Style));
    }

    [Fact]
    public void Validate_WhenBothNull_ShouldHaveValidationError()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            SongIds = null,
            SpotifyTrackIds = null
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage == "Either Song IDs, Spotify Track IDs, or a playlist URL is required.");
    }

    [Fact]
    public void Validate_WhenBothEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>([]),
            SpotifyTrackIds = new ReadOnlyCollection<string>([])
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage == "Either Song IDs, Spotify Track IDs, or a playlist URL is required.");
    }

    [Fact]
    public void Validate_WhenLessThanTwoSongIds_ShouldHaveValidationError()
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
        result.Errors.Should().Contain(e => e.ErrorMessage == "At least 2 songs are required to generate a quiz.");
    }

    [Fact]
    public void Validate_WhenLessThanTwoSpotifyTrackIds_ShouldHaveValidationError()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            SpotifyTrackIds = new ReadOnlyCollection<string>(["track-1"])
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage == "At least 2 songs are required to generate a quiz.");
    }

    [Fact]
    public void Validate_WhenTwoOrMoreSongIds_ShouldNotHaveValidationErrors()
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
    public void Validate_WhenTwoOrMoreSpotifyTrackIds_ShouldNotHaveValidationErrors()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            SpotifyTrackIds = new ReadOnlyCollection<string>(["track-1", "track-2"])
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Validate_WhenManySongIds_ShouldNotHaveValidationErrors()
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

    [Fact]
    public void Validate_WhenSpotifyTrackIdEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            SpotifyTrackIds = new ReadOnlyCollection<string>(["track-1", ""])
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage == "Spotify track identifier must not be empty.");
    }

    [Fact]
    public void Validate_WhenSpotifyTrackIdTooLong_ShouldHaveValidationError()
    {
        // Arrange
        var command = new GenerateQuizCommand
        {
            SpotifyTrackIds = new ReadOnlyCollection<string>(["track-1", new string('x', 37)])
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage == "Spotify track identifier must not exceed 36 characters.");
    }

    [Fact]
    public void Validate_WhenTooManySongIds_ShouldHaveValidationError()
    {
        // Arrange
        var songIds = Enumerable.Range(0, 26).Select(_ => Guid.NewGuid()).ToList();
        var command = new GenerateQuizCommand
        {
            SongIds = new ReadOnlyCollection<Guid>(songIds)
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage == "Maximum 25 songs are allowed per quiz.");
    }

    [Fact]
    public void Validate_WhenTooManySpotifyTrackIds_ShouldHaveValidationError()
    {
        // Arrange
        var trackIds = Enumerable.Range(0, 26).Select(i => $"track-{i}").ToList();
        var command = new GenerateQuizCommand
        {
            SpotifyTrackIds = new ReadOnlyCollection<string>(trackIds)
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage == "Maximum 25 songs are allowed per quiz.");
    }
    [Theory]
    [InlineData(null)]
    [InlineData(QuizLength.Short)]
    [InlineData(QuizLength.Medium)]
    [InlineData(QuizLength.Long)]
    public void Validate_WithKnownOrMissingLength_IsValid(QuizLength? length)
    {
        var command = new GenerateQuizCommand { PlaylistUrl = "https://open.spotify.com/playlist/37i9dQZF1DXcBWIGoYBM5M", Length = length };

        _validator.Validate(command).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_WithUnknownLength_ShouldHaveValidationError()
    {
        var command = new GenerateQuizCommand { PlaylistUrl = "https://open.spotify.com/playlist/37i9dQZF1DXcBWIGoYBM5M", Length = (QuizLength)42 };

        var result = _validator.Validate(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage == "Length must be Short, Medium or Long.");
    }
}