using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Sections.Commands;

public sealed record DeleteSectionCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteSectionCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<DeleteSectionCommand>
{
    public async Task<Result> Handle(DeleteSectionCommand command, CancellationToken cancellationToken = default)
    {
        var section = await context.Sections
            .Include(x => x.Questions)
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (section == null)
        {
            return Result.Failure(SectionErrors.NotFound);
        }

        // Remove all questions from the section first
        section.Questions.Clear();
        
        context.Sections.Remove(section);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
