using Application.Features.Questions.Commands;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Questions.Commands;

public sealed class CreateQuestionCommandValidatorTests
{
    private readonly CreateQuestionCommandValidator _validator = new();

    [Fact]
    public void Validate_WhenSongIdEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateQuestionCommand
        {
            SongId = Guid.Empty,
            Question = "What year was this song released?",
            Answer = "2020"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "SongId" && e.ErrorMessage == "Song ID is required.");
    }

    [Fact]
    public void Validate_WhenQuestionEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateQuestionCommand
        {
            SongId = Guid.NewGuid(),
            Question = string.Empty,
            Answer = "2020"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Question" && e.ErrorMessage == "Question is required.");
    }

    [Fact]
    public void Validate_WhenQuestionExceeds500Characters_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateQuestionCommand
        {
            SongId = Guid.NewGuid(),
            Question = new string('a', 501),
            Answer = "2020"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Question" && e.ErrorMessage == "Question must not exceed 500 characters.");
    }

    [Fact]
    public void Validate_WhenAnswerEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateQuestionCommand
        {
            SongId = Guid.NewGuid(),
            Question = "What year was this song released?",
            Answer = string.Empty
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Answer" && e.ErrorMessage == "Answer is required.");
    }

    [Fact]
    public void Validate_WhenAnswerExceeds200Characters_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateQuestionCommand
        {
            SongId = Guid.NewGuid(),
            Question = "What year was this song released?",
            Answer = new string('a', 201)
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Answer" && e.ErrorMessage == "Answer must not exceed 200 characters.");
    }

    [Fact]
    public void Validate_WhenAllFieldsValid_ShouldNotHaveValidationErrors()
    {
        // Arrange
        var command = new CreateQuestionCommand
        {
            SongId = Guid.NewGuid(),
            Question = "What year was this song released?",
            Answer = "2020"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }
}
