using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Moderation.Commands;

/// <summary>
/// Removes an admin-managed moderation term. Admin only (enforced at the endpoint).
/// </summary>
public sealed record DeleteModerationTermCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteModerationTermCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<DeleteModerationTermCommand>
{
    public async Task<Result> Handle(DeleteModerationTermCommand command, CancellationToken cancellationToken = default)
    {
        var term = await context.ModerationTerms
            .FirstOrDefaultAsync(t => t.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (term is null)
        {
            return Result.Failure(ModerationErrors.TermNotFound);
        }

        context.ModerationTerms.Remove(term);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
