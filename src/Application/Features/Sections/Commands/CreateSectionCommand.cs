using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;

using SharedKernel;

namespace Application.Features.Sections.Commands;

public sealed record CreateSectionCommand : ICommand<SectionDto>
{
    public required string Title { get; init; }
    public required string Description { get; init; }
}

internal sealed class CreateSectionCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<CreateSectionCommand, SectionDto>
{
    public async Task<Result<SectionDto>> Handle(CreateSectionCommand command, CancellationToken cancellationToken = default)
    {
        var section = new Section { Title = command.Title, Description = command.Description };
        context.Sections.Add(section);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new SectionDto
        {
            Id = section.Id,
            Title = section.Title,
            Description = section.Description,
            Questions = []
        };
    }
}