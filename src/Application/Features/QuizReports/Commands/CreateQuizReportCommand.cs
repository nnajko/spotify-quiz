using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizReports.Commands;

/// <summary>
/// A player reports a quiz (QuestionId null) or one of its questions as wrong or
/// inappropriate. Anonymous reports are allowed; the client IP is only used for rate
/// limiting and is never stored.
/// </summary>
public sealed record CreateQuizReportCommand : ICommand
{
    public required Guid QuizId { get; init; }
    public Guid? QuestionId { get; init; }
    public required QuizReportReason Reason { get; init; }
    public string? Comment { get; init; }

    /// <summary>
    /// Client IP for rate limiting (set by the endpoint, not persisted).
    /// </summary>
    public string? ClientIp { get; init; }
}

internal sealed partial class CreateQuizReportCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IRateLimitService rateLimitService,
    TimeProvider timeProvider,
    ILogger<CreateQuizReportCommandHandler> logger
) : ICommandHandler<CreateQuizReportCommand>
{
    private const string RateLimitKey = "quiz-report";
    private const int MaxReportsPerHour = 10;
    private const int RateLimitWindowMinutes = 60;

    public async Task<Result> Handle(CreateQuizReportCommand command, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(command.Reason))
        {
            return Result.Failure(QuizReportErrors.InvalidReason);
        }

        var comment = string.IsNullOrWhiteSpace(command.Comment) ? null : command.Comment.Trim();
        if (comment is { Length: > QuizReport.MaxCommentLength })
        {
            return Result.Failure(QuizReportErrors.CommentTooLong);
        }

        var quiz = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == command.QuizId)
            .Select(q => new { q.OwnerId, q.PublicationStatus })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        // Same visibility rule as GetQuizQuery: unpublished quizzes look like they don't exist
        // to anyone but the owner and admins.
        var canView = quiz is not null
            && (quiz.PublicationStatus == PublicationStatus.Approved
                || currentUser.IsAdmin
                || (currentUser.UserId is { } viewerId && quiz.OwnerId == viewerId));
        if (!canView)
        {
            return Result.Failure(QuizErrors.NotFound);
        }

        // The question id is a song question in music quizzes and a trivia question in trivia quizzes.
        Guid? songQuestionId = null;
        Guid? triviaQuestionId = null;
        if (command.QuestionId is { } questionId)
        {
            var sections = context.Quizzes.Where(q => q.Id == command.QuizId).SelectMany(q => q.Sections);
            if (await sections.SelectMany(s => s.Questions).AnyAsync(q => q.Id == questionId, cancellationToken).ConfigureAwait(false))
            {
                songQuestionId = questionId;
            }
            else if (await sections.SelectMany(s => s.TriviaQuestions).AnyAsync(q => q.Id == questionId, cancellationToken).ConfigureAwait(false))
            {
                triviaQuestionId = questionId;
            }
            else
            {
                return Result.Failure(QuizReportErrors.UnknownQuestion);
            }
        }

        var rateLimitIdentity = currentUser.UserId?.ToString() ?? command.ClientIp;
        if (!string.IsNullOrEmpty(rateLimitIdentity)
            && !rateLimitService.TryAcquire(RateLimitKey, rateLimitIdentity, MaxReportsPerHour, RateLimitWindowMinutes))
        {
            return Result.Failure(QuizReportErrors.RateLimited);
        }

        // A logged-in user reporting the same thing again while it's still open counts once.
        if (currentUser.UserId is { } reporterId)
        {
            var duplicate = await context.QuizReports
                .AnyAsync(r => r.QuizId == command.QuizId
                               && r.QuestionId == songQuestionId
                               && r.TriviaQuestionId == triviaQuestionId
                               && r.Reason == command.Reason
                               && r.ReporterUserId == reporterId
                               && r.Status == QuizReportStatus.Open,
                    cancellationToken)
                .ConfigureAwait(false);
            if (duplicate)
            {
                return Result.Success();
            }
        }

        context.QuizReports.Add(new QuizReport
        {
            QuizId = command.QuizId,
            QuestionId = songQuestionId,
            TriviaQuestionId = triviaQuestionId,
            Reason = command.Reason,
            Comment = comment,
            ReporterUserId = currentUser.UserId,
            CreatedAt = timeProvider.GetUtcNow()
        });
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        LogReportCreated(command.QuizId, command.QuestionId, command.Reason);
        return Result.Success();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Quiz {QuizId} reported (question {QuestionId}): {Reason}")]
    private partial void LogReportCreated(Guid quizId, Guid? questionId, QuizReportReason reason);
}
