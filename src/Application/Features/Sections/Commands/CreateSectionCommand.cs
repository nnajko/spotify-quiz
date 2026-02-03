using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Common;
using Domain.Entities;

using SharedKernel;

namespace Application.Features.Sections.Commands;

public sealed record CreateSectionCommand : ICommand<Section>
{
    public required string Title { get; init; }
    public required string Description { get; init; }
}

internal sealed class CreateSectionCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<CreateSectionCommand, Section>
{
    public async Task<Result<Section>> Handle(CreateSectionCommand command, CancellationToken cancellationToken = default)
    {
        var section = new Section { Title = command.Title, Description = command.Description };
        context.Sections.Add(section);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return section;
    }
}