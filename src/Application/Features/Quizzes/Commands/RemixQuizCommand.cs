using System.Collections.ObjectModel;

using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

/// <summary>
/// Copies an approved quiz (sections, questions and song links) into a new private draft owned
/// by the current user. Free and AI-free: nothing is regenerated.
/// </summary>
public sealed record RemixQuizCommand : ICommand<RemixQuizResultDto>
{
    public required Guid QuizId { get; init; }
}

public sealed record RemixQuizResultDto
{
    public required Guid Id { get; init; }
}

internal sealed partial class RemixQuizCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IRateLimitService rateLimitService,
    IQuizSettings quizSettings,
    ICacheInvalidationService cacheInvalidation,
    ILogger<RemixQuizCommandHandler> logger
) : ICommandHandler<RemixQuizCommand, RemixQuizResultDto>
{
    private const string RateLimitKey = "remix";
    private const int MaxRemixesPerWindow = 10;
    private const int RateLimitWindowMinutes = 60;
    private const int MaxTitleLength = 100;
    private const string RemixSuffix = " (remix)";

    public async Task<Result<RemixQuizResultDto>> Handle(RemixQuizCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<RemixQuizResultDto>(UserErrors.Unauthorized);
        }

        var original = await context.Quizzes
            .Include(q => q.Sections)
            .ThenInclude(s => s.Questions)
            .Include(q => q.Sections)
            .ThenInclude(s => s.TriviaQuestions)
            .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        // Only public quizzes can be remixed; don't reveal that a private quiz exists
        if (original is null || original.PublicationStatus != PublicationStatus.Approved)
        {
            return Result.Failure<RemixQuizResultDto>(QuizErrors.NotFound);
        }

        if (!rateLimitService.TryAcquire(RateLimitKey, userId.ToString(), MaxRemixesPerWindow, RateLimitWindowMinutes))
        {
            return Result.Failure<RemixQuizResultDto>(QuizErrors.RemixRateLimited);
        }

        var remix = new Quiz
        {
            Title = BuildTitle(original.Title),
            Description = original.Description,
            DecisiveQuestion = original.DecisiveQuestion,
            DecisiveAnswer = original.DecisiveAnswer,
            OwnerId = userId,
            OriginalQuizId = original.Id,
            CoverImageUrl = original.CoverImageUrl,
            CoverImageThumbUrl = original.CoverImageThumbUrl,
            CoverImageAuthor = original.CoverImageAuthor,
            CoverImageAuthorUrl = original.CoverImageAuthorUrl,
            CoverImageSearchKeywords = original.CoverImageSearchKeywords,
            // Remixes don't get free AI question regenerations; otherwise remixing the same quiz
            // repeatedly would be a way around the per-quiz regeneration cap
            RegenerationsUsed = quizSettings.RegenerationCap,
            Style = original.Style,
            Kind = original.Kind,
            Topic = original.Topic,
            SourcePlaylistIds = original.SourcePlaylistIds,
            Sections = new Collection<Section>([.. original.Sections
                .OrderBy(s => s.Order)
                .ThenBy(s => s.Created)
                .Select((section, sectionIndex) => new Section
                {
                    Title = section.Title,
                    Description = section.Description,
                    Order = sectionIndex,
                    Questions = new Collection<Question>([.. section.Questions
                        .OrderBy(q => q.Order)
                        .ThenBy(q => q.Created)
                        .Select((question, questionIndex) => new Question
                        {
                            SongId = question.SongId,
                            SongQuestion = question.SongQuestion,
                            SongAnswer = question.SongAnswer,
                            Order = questionIndex
                        })]),
                    TriviaQuestions = new Collection<TriviaQuestion>([.. section.TriviaQuestions
                        .OrderBy(q => q.Order)
                        .ThenBy(q => q.Created)
                        .Select((question, questionIndex) => new TriviaQuestion
                        {
                            Text = question.Text,
                            CorrectAnswer = question.CorrectAnswer,
                            WrongAnswer1 = question.WrongAnswer1,
                            WrongAnswer2 = question.WrongAnswer2,
                            WrongAnswer3 = question.WrongAnswer3,
                            Order = questionIndex
                        })])
                })])
        };

        context.Quizzes.Add(remix);
        original.RemixCount += 1;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        cacheInvalidation.InvalidateQuiz(original.Id);
        cacheInvalidation.InvalidateUserQuizzes(userId);

        LogQuizRemixed(original.Id, remix.Id, userId);

        return new RemixQuizResultDto { Id = remix.Id };
    }

    internal static string BuildTitle(string originalTitle)
    {
        var maxBase = MaxTitleLength - RemixSuffix.Length;
        var baseTitle = originalTitle.Length > maxBase ? originalTitle[..maxBase].TrimEnd() : originalTitle;
        return baseTitle + RemixSuffix;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Quiz {OriginalQuizId} remixed into {RemixQuizId} by user {UserId}")]
    private partial void LogQuizRemixed(Guid originalQuizId, Guid remixQuizId, Guid userId);
}
