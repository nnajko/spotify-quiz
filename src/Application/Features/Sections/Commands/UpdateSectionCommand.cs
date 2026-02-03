using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Sections.Commands;

public sealed record UpdateSectionCommand : ICommand<SectionDto>
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
}

internal sealed class UpdateSectionCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<UpdateSectionCommand, SectionDto>
{
    public async Task<Result<SectionDto>> Handle(UpdateSectionCommand command, CancellationToken cancellationToken = default)
    {
        var section = await context.Sections
            .Include(x => x.Questions)
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (section == null)
        {
            return Result.Failure<SectionDto>(SectionErrors.NotFound);
        }

        var entry = context.Sections.Entry(section);
        entry.CurrentValues.SetValues(new 
        { 
            Title = command.Title, 
            Description = command.Description
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new SectionDto
        {
            Id = section.Id,
            Title = command.Title,
            Description = command.Description,
            Questions = section.Questions.Select(q => new QuestionDto
            {
                Id = q.Id,
                SongId = q.SongId,
                Question = q.SongQuestion,
                Answer = q.SongAnswer
            }).ToList()
        };
    }
}
