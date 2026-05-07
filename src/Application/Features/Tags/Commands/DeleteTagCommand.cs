using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Tags.Commands;

public sealed record DeleteTagCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteTagCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : ICommandHandler<DeleteTagCommand>
{
    public async Task<Result> Handle(DeleteTagCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure(UserErrors.NotAuthorized);
        }

        var tag = await context.Tags.FirstOrDefaultAsync(t => t.Id == command.Id, cancellationToken).ConfigureAwait(false);
        if (tag is null)
        {
            return Result.Failure(TagErrors.NotFound);
        }

        context.Tags.Remove(tag);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
