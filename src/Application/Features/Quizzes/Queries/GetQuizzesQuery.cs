using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.MultipleChoice;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Queries;

public sealed record GetQuizzesQuery : IQuery<IReadOnlyList<QuizDto>>;

internal sealed class GetQuizzesQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetQuizzesQuery, IReadOnlyList<QuizDto>>
{
    public async Task<Result<IReadOnlyList<QuizDto>>> Handle(GetQuizzesQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is null)
        {
            return Result.Failure<IReadOnlyList<QuizDto>>(UserErrors.NotAuthorized);
        }

        // "My quizzes": only the caller's own quizzes (any status), for admins too. Admins find
        // other users' quizzes in the paginated /api/admin/quizzes list.
        var quizzes = await context.Quizzes
            .AsNoTracking()
            .Where(x => x.OwnerId == currentUser.UserId)
            .OrderByDescending(x => x.Created)
            .Select(x => new QuizDto
            {
                Id = x.Id,
                Title = x.Title,
                Description = x.Description,
                DecisiveQuestion = x.DecisiveQuestion,
                DecisiveAnswer = x.DecisiveAnswer,
                IsPublic = x.IsPublic,
                PublicationStatus = x.PublicationStatus.ToString(),
                Style = x.Style.ToString(),
                CanReplaceSongs = x.SourcePlaylistIds != null,
                RejectionReason = x.RejectionReason,
                OwnerId = x.OwnerId,
                CoverImageUrl = x.CoverImageUrl,
                CoverImageThumbUrl = x.CoverImageThumbUrl,
                CoverImageAuthor = x.CoverImageAuthor,
                CoverImageAuthorUrl = x.CoverImageAuthorUrl,
                Kind = x.Kind.ToString(),
                Topic = x.Topic,
                IsPartyOnly = x.IsPartyOnly,
                Sections = x.Sections.Select(s => new SectionDto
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
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return await AddTriviaQuestionsAsync(quizzes, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Trivia sections have no song questions; fill in their multiple-choice questions instead.</summary>
    private async Task<List<QuizDto>> AddTriviaQuestionsAsync(List<QuizDto> quizzes, CancellationToken cancellationToken)
    {
        var triviaSectionIds = quizzes
            .Where(q => q.Kind == nameof(QuizKind.Trivia))
            .SelectMany(q => q.Sections)
            .Select(s => s.Id)
            .ToList();
        if (triviaSectionIds.Count == 0)
        {
            return quizzes;
        }

        var bySection = (await context.TriviaQuestions
                .AsNoTracking()
                .Where(t => triviaSectionIds.Contains(t.SectionId))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .GroupBy(t => t.SectionId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<QuestionDto>)[.. g.OrderBy(t => t.Order).ThenBy(t => t.Created).Select(TriviaQuestionMapping.ToDto)]);

        return [.. quizzes.Select(quiz => quiz.Kind != nameof(QuizKind.Trivia)
            ? quiz
            : quiz with
            {
                Sections = [.. quiz.Sections.Select(section => section with
                {
                    Questions = bySection.GetValueOrDefault(section.Id) ?? []
                })]
            })];
    }
}