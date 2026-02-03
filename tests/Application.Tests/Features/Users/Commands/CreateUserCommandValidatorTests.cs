using Application.Features.Users.Commands;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Users.Commands;

public sealed class CreateUserCommandValidatorTests
{
    private readonly CreateUserCommandValidator _validator = new();

    [Fact]
    public void Validate_WhenEmailEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateUserCommand
        {
            Email = string.Empty,
            FirstName = "John",
            LastName = "Doe",
            Password = "password123"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Email" && e.ErrorMessage == "Email is required.");
    }

    [Fact]
    public void Validate_WhenEmailInvalid_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateUserCommand
        {
            Email = "invalid-email",
            FirstName = "John",
            LastName = "Doe",
            Password = "password123"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Email" && e.ErrorMessage == "Email must be a valid email address.");
    }

    [Fact]
    public void Validate_WhenEmailExceeds75Characters_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateUserCommand
        {
            Email = new string('a', 70) + "@test.com",
            FirstName = "John",
            LastName = "Doe",
            Password = "password123"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Email" && e.ErrorMessage == "Email must not exceed 75 characters.");
    }

    [Fact]
    public void Validate_WhenFirstNameEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateUserCommand
        {
            Email = "test@example.com",
            FirstName = string.Empty,
            LastName = "Doe",
            Password = "password123"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "FirstName" && e.ErrorMessage == "First name is required.");
    }

    [Fact]
    public void Validate_WhenLastNameEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateUserCommand
        {
            Email = "test@example.com",
            FirstName = "John",
            LastName = string.Empty,
            Password = "password123"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "LastName" && e.ErrorMessage == "Last name is required.");
    }

    [Fact]
    public void Validate_WhenPasswordTooShort_ShouldHaveValidationError()
    {
        // Arrange
        var command = new CreateUserCommand
        {
            Email = "test@example.com",
            FirstName = "John",
            LastName = "Doe",
            Password = "short"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Password" && e.ErrorMessage == "Password must be at least 8 characters long.");
    }

    [Fact]
    public void Validate_WhenAllFieldsValid_ShouldNotHaveValidationErrors()
    {
        // Arrange
        var command = new CreateUserCommand
        {
            Email = "valid@example.com",
            FirstName = "John",
            LastName = "Doe",
            Password = "password123"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }
}
