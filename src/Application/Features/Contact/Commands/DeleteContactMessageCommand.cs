using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Contact.Commands;

public sealed record DeleteContactMessageCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteContactMessageCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<DeleteContactMessageCommand>
{
    public async Task<Result> Handle(DeleteContactMessageCommand command, CancellationToken cancellationToken = default)
    {
        var message = await context.ContactMessages
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (message is null)
        {
            return Result.Failure(ContactErrors.MessageNotFound);
        }

        context.ContactMessages.Remove(message);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
