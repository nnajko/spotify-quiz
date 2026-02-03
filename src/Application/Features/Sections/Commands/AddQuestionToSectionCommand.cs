using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Sections.Commands;

public sealed record AddQuestionToSectionCommand : ICommand
{
    public required Guid QuestionId { get; init; }
    public required Guid SectionId { get; init; }
}

internal sealed class AddQuestionToSectionCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<AddQuestionToSectionCommand>
{
    public async Task<Result> Handle(AddQuestionToSectionCommand command, CancellationToken cancellationToken = default)
    {
        var question = await context.Questions.FirstOrDefaultAsync(x => x.Id == command.QuestionId, cancellationToken)
            .ConfigureAwait(false);

        if (question == null)
        {
            return Result.Failure(QuestionErrors.NotFound);
        }

        var section = await context.Sections.FirstOrDefaultAsync(x => x.Id == command.SectionId, cancellationToken)
            .ConfigureAwait(false);

        if (section == null)
        {
            return Result.Failure(SectionErrors.NotFound);
        }
        
        section.Questions.Add(question);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}