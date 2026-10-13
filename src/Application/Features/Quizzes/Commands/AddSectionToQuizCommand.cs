using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

public sealed record AddSectionToQuizCommand : ICommand<SectionDto>
{
    public required Guid QuizId { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
}

internal sealed class AddSectionToQuizCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<AddSectionToQuizCommand, SectionDto>
{
    private const int MaxSectionsPerQuiz = 20;

    public async Task<Result<SectionDto>> Handle(AddSectionToQuizCommand command, CancellationToken cancellationToken = default)
    {
        var quiz = await context.Quizzes
            .Include(x => x.Sections)
            .FirstOrDefaultAsync(x => x.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<SectionDto>(QuizErrors.NotFound);
        }

        if (!currentUser.IsAdmin && quiz.OwnerId != currentUser.UserId)
        {
            return Result.Failure<SectionDto>(QuizErrors.NotAuthorized);
        }

        if (quiz.Sections.Count >= MaxSectionsPerQuiz)
        {
            return Result.Failure<SectionDto>(QuizErrors.TooManySections);
        }

        var nextOrder = quiz.Sections.Count == 0 ? 0 : quiz.Sections.Max(s => s.Order) + 1;

        var section = new Section
        {
            Title = command.Title,
            Description = command.Description,
            Order = nextOrder
        };

        QuizModeration.RequireReapprovalAfterOwnerEdit([quiz], currentUser);
        quiz.Sections.Add(section);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        cacheInvalidation.InvalidateQuiz(quiz.Id);

        return new SectionDto
        {
            Id = section.Id,
            Title = section.Title,
            Description = section.Description,
            Questions = []
        };
    }
}
