using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.MultipleChoice;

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
            .Include(x => x.Sections)
            .ThenInclude(x => x.TriviaQuestions)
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

        QuizModeration.RequireReapprovalAfterOwnerEdit([quiz], currentUser);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Always invalidate: the quiz may just have left the approved state
        cacheInvalidation.InvalidateQuiz(quiz);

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
            Kind = quiz.Kind.ToString(),
            Topic = quiz.Topic,
            IsPartyOnly = quiz.IsPartyOnly,
            Sections = quiz.Sections.Select(s => new SectionDto
            {
                Id = s.Id,
                Title = s.Title,
                Description = s.Description,
                Questions = s.TriviaQuestions.Count > 0
                    ? s.TriviaQuestions.OrderBy(t => t.Order).ThenBy(t => t.Created).Select(TriviaQuestionMapping.ToDto).ToList()
                    : s.Questions.Select(q => new QuestionDto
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