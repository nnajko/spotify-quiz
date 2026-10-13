using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

public sealed record UpdateQuizCommand : ICommand<QuizDto>
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string DecisiveQuestion { get; init; }
    public required string DecisiveAnswer { get; init; }
    /// <summary>If non-null, replaces the quiz's tag set with these tag IDs (max 8, all must be active).</summary>
    public IReadOnlyList<Guid>? TagIds { get; init; }
}

internal sealed class UpdateQuizCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation,
    IQuizSettings quizSettings
) : ICommandHandler<UpdateQuizCommand, QuizDto>
{
    public async Task<Result<QuizDto>> Handle(UpdateQuizCommand command, CancellationToken cancellationToken = default)
    {
        var quiz = await context.Quizzes
            .Include(x => x.Sections)
            .ThenInclude(x => x.Questions)
            .Include(x => x.Tags)
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (quiz == null)
        {
            return Result.Failure<QuizDto>(QuizErrors.NotFound);
        }

        // Check authorization: user must be the owner or an admin
        if (!currentUser.IsAdmin)
        {
            if (quiz.OwnerId is null || quiz.OwnerId != currentUser.UserId)
            {
                return Result.Failure<QuizDto>(QuizErrors.NotAuthorized);
            }
        }

        var entry = context.Quizzes.Entry(quiz);
        entry.CurrentValues.SetValues(new
        {
            Title = command.Title,
            Description = command.Description,
            DecisiveQuestion = command.DecisiveQuestion,
            DecisiveAnswer = command.DecisiveAnswer
        });

        // Replace the tag set when TagIds is provided. A null means "leave tags alone".
        if (command.TagIds is not null)
        {
            if (command.TagIds.Count > 8)
            {
                return Result.Failure<QuizDto>(TagErrors.TooManyTags);
            }

            var tags = await context.Tags
                .Where(t => command.TagIds.Contains(t.Id))
                .ToArrayAsync(cancellationToken)
                .ConfigureAwait(false);

            if (tags.Length != command.TagIds.Count)
            {
                return Result.Failure<QuizDto>(TagErrors.NotFound);
            }
            if (tags.Any(t => !t.IsActive))
            {
                return Result.Failure<QuizDto>(TagErrors.TagInactive);
            }

            quiz.Tags.Clear();
            foreach (var tag in tags)
            {
                quiz.Tags.Add(tag);
            }
        }

        QuizModeration.RequireReapprovalAfterOwnerEdit([quiz], currentUser);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Always invalidate: the quiz may just have left the approved state
        cacheInvalidation.InvalidateQuiz(quiz.Id);

        return new QuizDto
        {
            Id = quiz.Id,
            Title = command.Title,
            Description = command.Description,
            DecisiveQuestion = command.DecisiveQuestion,
            DecisiveAnswer = command.DecisiveAnswer,
            IsPublic = quiz.IsPublic,
            PublicationStatus = quiz.PublicationStatus.ToString(),
            Style = quiz.Style.ToString(),
            CanReplaceSongs = quiz.SourcePlaylistIds != null,
            RejectionReason = quiz.RejectionReason,
            OwnerId = quiz.OwnerId,
            RegenerationsUsed = quiz.RegenerationsUsed,
            RegenerationCap = quizSettings.RegenerationCap,
            Tags = quiz.Tags
                .OrderBy(t => t.Name)
                .Select(t => new TagDto { Id = t.Id, Slug = t.Slug, Name = t.Name, IsActive = t.IsActive })
                .ToList(),
            Sections = quiz.Sections.Select(s => new SectionDto
            {
                Id = s.Id,
                Title = s.Title,
                Description = s.Description,
                Questions = s.Questions.Select(q => new QuestionDto
                {
                    Id = q.Id,
                    SongId = q.SongId,
                    Question = q.SongQuestion,
                    Answer = q.SongAnswer
                }).ToList()
            }).ToList()
        };
    }
}