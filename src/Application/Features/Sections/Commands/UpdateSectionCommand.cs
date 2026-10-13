using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Features.Quizzes;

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
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<UpdateSectionCommand, SectionDto>
{
    public async Task<Result<SectionDto>> Handle(UpdateSectionCommand command, CancellationToken cancellationToken = default)
    {
        var section = await context.Sections
            .Include(x => x.Questions)
            .Include(x => x.Quizzes)
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (section == null)
        {
            return Result.Failure<SectionDto>(SectionErrors.NotFound);
        }

        // Check authorization: user must own at least one quiz containing this section, or be admin
        if (!currentUser.IsAdmin)
        {
            var userOwnsQuiz = section.Quizzes.Any(q => q.OwnerId == currentUser.UserId);
            if (!userOwnsQuiz)
            {
                return Result.Failure<SectionDto>(SectionErrors.NotAuthorized);
            }
        }

        var entry = context.Sections.Entry(section);
        entry.CurrentValues.SetValues(new
        {
            Title = command.Title,
            Description = command.Description
        });

        QuizModeration.RequireReapprovalAfterOwnerEdit(section.Quizzes, currentUser);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache(section.Quizzes, cacheInvalidation);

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