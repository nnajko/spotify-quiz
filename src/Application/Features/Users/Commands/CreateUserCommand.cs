using System.Security.Cryptography;

using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record CreateUserCommand : ICommand<UserDto>
{
    public required string Email { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required string Password { get; init; }
}

internal sealed partial class CreateUserCommandHandler(
    IApplicationDbContext context,
    IPasswordHasher passwordHasher,
    IEmailService emailService,
    ILogger<CreateUserCommandHandler> logger
) : ICommandHandler<CreateUserCommand, UserDto>
{
    private const int TokenExpirationHours = 24;

    public async Task<Result<UserDto>> Handle(CreateUserCommand command, CancellationToken cancellationToken = default)
    {
        var email = EmailNormalizer.Normalize(command.Email);

        var exists = await context.Users
#pragma warning disable CA1304, CA1311, CA1862 // EF translates ToLower() to SQL lower()
            .AnyAsync(x => x.Email.ToLower() == email, cancellationToken)
#pragma warning restore CA1304, CA1311, CA1862
            .ConfigureAwait(false);
        if (exists)
        {
            return Result.Failure<UserDto>(UserErrors.AlreadyExists);
        }

        var user = new User
        {
            FirstName = command.FirstName,
            LastName = command.LastName,
            Email = email,
            PasswordHash = passwordHasher.Hash(command.Password)
        };

        context.Users.Add(user);

        // Generate email verification token
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var tokenHash = ForgotPasswordCommandHandler.HashToken(rawToken);

        var verificationToken = new EmailVerificationToken
        {
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresOnUtc = DateTimeOffset.UtcNow.AddHours(TokenExpirationHours)
        };

        context.EmailVerificationTokens.Add(verificationToken);

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            return Result.Failure<UserDto>(UserErrors.AlreadyExists);
        }

        // Send verification email
        var emailResult = await emailService.SendEmailVerificationAsync(
            user.Email,
            user.FirstName,
            rawToken,
            user.LanguagePreference,
            cancellationToken).ConfigureAwait(false);

        if (emailResult.IsFailure)
        {
            LogEmailFailed(user.Id, user.Email, emailResult.ApplicationError.Message);
        }

        LogUserCreated(user.Id, user.Email);

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Role = user.Role,
            LanguagePreference = user.LanguagePreference
        };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} created with email {Email}, verification email sent")]
    private partial void LogUserCreated(Guid userId, string email);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to send verification email to {Email} for user {UserId}: {Error}")]
    private partial void LogEmailFailed(Guid userId, string email, string error);
}