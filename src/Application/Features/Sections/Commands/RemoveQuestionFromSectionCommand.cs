using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Sections.Commands;

public sealed record RemoveQuestionFromSectionCommand : ICommand
{
    public required Guid SectionId { get; init; }
    public required Guid QuestionId { get; init; }
}

internal sealed class RemoveQuestionFromSectionCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<RemoveQuestionFromSectionCommand>
{
    public async Task<Result> Handle(RemoveQuestionFromSectionCommand command, CancellationToken cancellationToken = default)
    {
        var section = await context.Sections
            .Include(x => x.Questions)
            .FirstOrDefaultAsync(x => x.Id == command.SectionId, cancellationToken)
            .ConfigureAwait(false);

        if (section == null)
        {
            return Result.Failure(SectionErrors.NotFound);
        }

        var question = section.Questions.FirstOrDefault(q => q.Id == command.QuestionId);
        if (question == null)
        {
            return Result.Failure(QuestionErrors.NotFound);
        }

        section.Questions.Remove(question);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
