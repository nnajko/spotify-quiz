using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Contact.Commands;

public sealed record MarkContactMessageReadCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class MarkContactMessageReadCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<MarkContactMessageReadCommand>
{
    public async Task<Result> Handle(MarkContactMessageReadCommand command, CancellationToken cancellationToken = default)
    {
        var message = await context.ContactMessages
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (message is null)
        {
            return Result.Failure(ContactErrors.MessageNotFound);
        }

        if (!message.IsRead)
        {
            message.IsRead = true;
            message.ReadAt = DateTimeOffset.UtcNow;
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return Result.Success();
    }
}
