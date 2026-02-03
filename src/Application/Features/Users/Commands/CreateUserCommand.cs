using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Events;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record CreateUserCommand : ICommand<User>
{
    public required string Email { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required string Password { get; init; }
}

internal sealed class CreateUserCommandHandler(
    IApplicationDbContext context,
    IPasswordHasher passwordHasher
) : ICommandHandler<CreateUserCommand, User>
{
    public async Task<Result<User>> Handle(CreateUserCommand command, CancellationToken cancellationToken = default)
    {
        var exists = await context.Users
            .AnyAsync(x => x.Email == command.Email, cancellationToken)
            .ConfigureAwait(false);
        if (exists)
        {
            return Result.Failure<User>(UserErrors.AlreadyExists);
        }

        var user = new User
        {
            FirstName = command.FirstName,
            LastName = command.LastName,
            Email = command.Email,
            PasswordHash = passwordHasher.Hash(command.Password)
        };

        user.AddDomainEvent(new UserRegisteredDomainEvent(user.Id));
        
        context.Users.Add(user);
        
        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            return Result.Failure<User>(UserErrors.AlreadyExists);
        }

        return user;
    }
}