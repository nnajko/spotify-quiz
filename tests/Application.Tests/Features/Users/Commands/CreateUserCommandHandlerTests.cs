using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Features.Users.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Users.Commands;

public sealed class CreateUserCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IEmailService _emailService;
    private readonly CreateUserCommandHandler _handler;

    public CreateUserCommandHandlerTests()
    {
        _context = MockDbContext.Create();
        _passwordHasher = Substitute.For<IPasswordHasher>();
        _passwordHasher.Hash(Arg.Any<string>()).Returns("hashed-password");
        _emailService = Substitute.For<IEmailService>();
        _emailService.SendEmailVerificationAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var logger = NullLogger<CreateUserCommandHandler>.Instance;
        _handler = new CreateUserCommandHandler(_context, _passwordHasher, _emailService, logger);
    }

    [Fact]
    public async Task Handle_WhenUserWithEmailAlreadyExists_ReturnsFailure()
    {
        // Arrange
        var existingEmail = "existing@example.com";
        _context.Users.Add(new User
        {
            Email = existingEmail,
            FirstName = "Existing",
            LastName = "User",
            PasswordHash = "hash"
        });
        await _context.SaveChangesAsync();

        var command = new CreateUserCommand
        {
            Email = existingEmail,
            FirstName = "New",
            LastName = "User",
            Password = "password123"
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(UserErrors.AlreadyExists);
    }

    [Fact]
    public async Task Handle_WhenEmailDiffersOnlyInCase_ReturnsAlreadyExists()
    {
        // Arrange
        _context.Users.Add(new User
        {
            Email = "Existing@Example.com",
            FirstName = "Existing",
            LastName = "User",
            PasswordHash = "hash"
        });
        await _context.SaveChangesAsync();

        var command = new CreateUserCommand
        {
            Email = " existing@example.COM ",
            FirstName = "New",
            LastName = "User",
            Password = "password123"
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(UserErrors.AlreadyExists);
    }

    [Fact]
    public async Task Handle_WhenValidCommand_CreatesUserSuccessfully()
    {
        // Arrange
        var command = new CreateUserCommand
        {
            Email = "newuser@example.com",
            FirstName = "John",
            LastName = "Doe",
            Password = "password123"
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
        result.Value.Email.Should().Be(command.Email);
        result.Value.FirstName.Should().Be(command.FirstName);
        result.Value.LastName.Should().Be(command.LastName);

        // Verify user was persisted with hashed password
        var savedUser = _context.Users.FirstOrDefault(u => u.Email == command.Email);
        savedUser.Should().NotBeNull();
        savedUser!.PasswordHash.Should().Be("hashed-password");
    }

    [Fact]
    public async Task Handle_WhenCreatingUser_HashesPassword()
    {
        // Arrange
        var command = new CreateUserCommand
        {
            Email = "test@example.com",
            FirstName = "Test",
            LastName = "User",
            Password = "mypassword"
        };

        // Act
        await _handler.Handle(command);

        // Assert
        _passwordHasher.Received(1).Hash("mypassword");
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}