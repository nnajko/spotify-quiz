using Application.Features.Sections.Commands;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Sections.Commands;

public sealed class CreateSectionCommandValidatorTests
{
    private readonly CreateSectionCommandValidator _validator = new();

    [Fact]
    public void Validate_WhenTitleEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateSectionCommand
        {
            Title = string.Empty,
            Description = "A valid description"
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
        var command = new CreateSectionCommand
        {
            Title = new string('a', 101),
            Description = "A valid description"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Title" && e.ErrorMessage == "Title must not exceed 100 characters.");
    }

    [Fact]
    public void Validate_WhenDescriptionEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateSectionCommand
        {
            Title = "Valid Title",
            Description = string.Empty
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Description" && e.ErrorMessage == "Description is required.");
    }

    [Fact]
    public void Validate_WhenDescriptionExceeds500Characters_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateSectionCommand
        {
            Title = "Valid Title",
            Description = new string('a', 501)
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Description" && e.ErrorMessage == "Description must not exceed 500 characters.");
    }

    [Fact]
    public void Validate_WhenAllFieldsValid_ShouldNotHaveValidationErrors()
    {
        // Arrange
        var command = new CreateSectionCommand
        {
            Title = "Valid Section Title",
            Description = "A valid description for this section"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }
}
