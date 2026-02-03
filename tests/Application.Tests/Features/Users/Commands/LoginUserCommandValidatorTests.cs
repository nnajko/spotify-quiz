using Application.Features.Users.Commands;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Users.Commands;

public sealed class LoginUserCommandValidatorTests
{
    private readonly LoginUserCommandValidator _validator = new();

    [Fact]
    public void Validate_WhenEmailEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new LoginUserCommand
        {
            Email = string.Empty,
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
        var command = new LoginUserCommand
        {
            Email = "invalid-email",
            Password = "password123"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Email" && e.ErrorMessage == "Email must be a valid email address.");
    }

    [Fact]
    public void Validate_WhenPasswordEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var command = new LoginUserCommand
        {
            Email = "test@example.com",
            Password = string.Empty
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Password" && e.ErrorMessage == "Password is required.");
    }

    [Fact]
    public void Validate_WhenAllFieldsValid_ShouldNotHaveValidationErrors()
    {
        // Arrange
        var command = new LoginUserCommand
        {
            Email = "valid@example.com",
            Password = "password123"
        };

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }
}
