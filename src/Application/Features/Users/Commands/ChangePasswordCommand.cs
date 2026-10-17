using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using FluentValidation;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record ChangePasswordCommand : ICommand
{
    public required string CurrentPassword { get; init; }
    public required string NewPassword { get; init; }
}

internal sealed class ChangePasswordCommandHandler(
    IApplicationDbContext context,
    IPasswordHasher passwordHasher,
    ICurrentUser currentUser
) : ICommandHandler<ChangePasswordCommand>
{
    public async Task<Result> Handle(ChangePasswordCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is null)
        {
            return Result.Failure(UserErrors.NotFound);
        }

        var user = await context.Users
            .FirstOrDefaultAsync(x => x.Id == currentUser.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (user == null)
        {
            return Result.Failure(UserErrors.NotFound);
        }

        var verified = passwordHasher.Verify(command.CurrentPassword, user.PasswordHash);
        if (!verified)
        {
            return Result.Failure(UserErrors.InvalidCurrentPassword);
        }

        user.PasswordHash = passwordHasher.Hash(command.NewPassword);

        // Revoke all sessions so a compromised refresh token stops working
        var refreshTokens = await context.RefreshTokens
            .Where(x => x.UserId == user.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        context.RefreshTokens.RemoveRange(refreshTokens);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}

internal sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("Current password is required.")
            .MaximumLength(128).WithMessage("Current password must not exceed 128 characters.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("New password is required.")
            .MinimumLength(8).WithMessage("New password must be at least 8 characters long.")
            .MaximumLength(128).WithMessage("New password must not exceed 128 characters.");
    }
}