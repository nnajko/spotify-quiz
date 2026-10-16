using System.Diagnostics;
using System.Text.Json;

using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Moderation.Text;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;

namespace Application.Features.Moderation.Commands;

/// <summary>
/// Runs the automated moderation review of a pending quiz: structural checks, word list, then AI.
/// Records the review and, in Auto mode, applies the decision. Called by the background moderation job.
/// </summary>
public sealed record RunQuizModerationCommand : ICommand
{
    public required Guid QuizId { get; init; }
}

internal sealed partial class RunQuizModerationCommandHandler(
    IApplicationDbContext context,
    IModerationSettings settings,
    IQuizModerationAi moderationAi,
    IModerationJobTrigger jobTrigger,
    ICacheInvalidationService cacheInvalidation,
    ILogger<RunQuizModerationCommandHandler> logger
) : ICommandHandler<RunQuizModerationCommand>
{
    // How long to wait before re-reviewing a quiz that changed while it was being reviewed.
    private static readonly TimeSpan StaleRetryDelay = TimeSpan.FromSeconds(30);

    public async Task<Result> Handle(RunQuizModerationCommand command, CancellationToken cancellationToken = default)
    {
        var mode = settings.Mode;
        if (mode == ModerationMode.Off)
        {
            return Result.Success();
        }

        var quiz = await LoadQuizAsync(command.QuizId, tracking: false, cancellationToken).ConfigureAwait(false);
        if (quiz is null || quiz.PublicationStatus != PublicationStatus.PendingApproval)
        {
            // Deleted, withdrawn or already decided by an admin - nothing to review.
            LogSkipped(logger, command.QuizId);
            return Result.Success();
        }

        var stopwatch = Stopwatch.StartNew();
        var content = await BuildContentAsync(quiz, cancellationToken).ConfigureAwait(false);
        var ownerLanguage = quiz.Owner?.LanguagePreference ?? "sv";

        // 1. Structural checks
        var deterministicIssues = DeterministicChecks.Run(quiz);

        // 2. Word list
        var matcher = await BuildMatcherAsync(cancellationToken).ConfigureAwait(false);
        var hits = matcher.FindHits(content.Fields, content.SongMetadata);

        // 3. AI
        var aiResult = await moderationAi.ReviewAsync(BuildAiRequest(content, hits, ownerLanguage), cancellationToken)
            .ConfigureAwait(false);
        var verdict = aiResult.IsSuccess ? aiResult.Value : null;
        if (aiResult.IsFailure)
        {
            LogAiFailed(logger, quiz.Id, aiResult.ApplicationError.Message);
        }

        var decision = ModerationDecisionPolicy.Decide(
            deterministicIssues.Count == 0, hits.Count, verdict, settings.AutoApproveMinConfidence);
        var action = ModerationDecisionPolicy.ActionFor(mode, decision);

        var review = new QuizModerationReview
        {
            QuizId = quiz.Id,
            ContentHash = content.ContentHash,
            Mode = mode,
            DeterministicChecksPassed = deterministicIssues.Count == 0,
            DeterministicIssuesJson = JsonSerializer.Serialize(deterministicIssues),
            WordListHitsJson = JsonSerializer.Serialize(hits),
            WordListHitCount = hits.Count,
            AiDecision = verdict?.Decision,
            AiConfidence = verdict?.Confidence,
            AiCategoriesJson = JsonSerializer.Serialize(verdict?.Categories ?? []),
            AiOffendingFieldsJson = JsonSerializer.Serialize(verdict?.OffendingFields ?? []),
            AiReasonForAdmin = Truncate(verdict?.ReasonForAdmin, 2000),
            AiFeedbackForUser = Truncate(verdict?.FeedbackForUser, 1000),
            AiError = aiResult.IsFailure ? Truncate(aiResult.ApplicationError.Message, 500) : null,
            ModelName = verdict?.ModelName ?? settings.ModelName,
            DurationMs = (int)stopwatch.ElapsedMilliseconds,
            FinalDecision = decision,
            AppliedAction = action
        };

        var changedStatus = false;
        if (action is ModerationAction.AutoApproved or ModerationAction.ChangesRequested)
        {
            changedStatus = await ApplyAsync(review, action, deterministicIssues, verdict, ownerLanguage, cancellationToken)
                .ConfigureAwait(false);
        }

        context.QuizModerationReviews.Add(review);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (changedStatus)
        {
            cacheInvalidation.InvalidateQuiz(quiz);
        }

        if (review.AppliedAction == ModerationAction.Stale)
        {
            await jobTrigger.TriggerQuizReviewAsync(quiz.Id, StaleRetryDelay).ConfigureAwait(false);
        }

        LogReviewed(logger, quiz.Id, mode, decision, review.AppliedAction, hits.Count, verdict?.Confidence);
        return Result.Success();
    }

    /// <summary>
    /// Applies an Auto-mode decision, unless the quiz changed or left the queue while it was being reviewed.
    /// </summary>
    private async Task<bool> ApplyAsync(
        QuizModerationReview review,
        ModerationAction action,
        IReadOnlyList<string> deterministicIssues,
        ModerationAiVerdict? verdict,
        string ownerLanguage,
        CancellationToken cancellationToken)
    {
        var quiz = await LoadQuizAsync(review.QuizId, tracking: true, cancellationToken).ConfigureAwait(false);
        if (quiz is null || quiz.PublicationStatus != PublicationStatus.PendingApproval)
        {
            review.AppliedAction = ModerationAction.None;
            return false;
        }

        var current = await BuildContentAsync(quiz, cancellationToken).ConfigureAwait(false);
        if (current.ContentHash != review.ContentHash)
        {
            review.AppliedAction = ModerationAction.Stale;
            return false;
        }

        if (action == ModerationAction.AutoApproved)
        {
            // Same effect as ApproveQuizCommand; no reviewer id marks it as approved by moderation.
            quiz.PublicationStatus = PublicationStatus.Approved;
            quiz.RejectionReason = null;
            quiz.ModerationFeedback = null;
            quiz.ReviewedAt = DateTimeOffset.UtcNow;
            quiz.ReviewedById = null;
            return true;
        }

        // Changes requested: back to draft (never the final Rejected state) with feedback for the owner.
        quiz.PublicationStatus = PublicationStatus.Draft;
        quiz.ModerationFeedback = BuildOwnerFeedback(deterministicIssues, verdict, ownerLanguage);
        quiz.ReviewedAt = DateTimeOffset.UtcNow;
        quiz.ReviewedById = null;
        return true;
    }

    internal static string BuildOwnerFeedback(IReadOnlyList<string> deterministicIssues, ModerationAiVerdict? verdict, string language)
    {
        var parts = new List<string>();
        if (deterministicIssues.Count > 0)
        {
            parts.Add(DeterministicChecks.Describe(deterministicIssues, language));
        }

        if (!string.IsNullOrWhiteSpace(verdict?.FeedbackForUser) && verdict.Decision == ModerationDecision.RequestChanges)
        {
            parts.Add(verdict.FeedbackForUser.Trim());
        }

        if (parts.Count == 0)
        {
            parts.Add(string.Equals(language, "en", StringComparison.OrdinalIgnoreCase)
                ? "Your quiz needs a few changes before it can be published. Please review the text and submit it again."
                : "Ditt quiz behöver några ändringar innan det kan publiceras. Gå igenom texten och skicka in det igen.");
        }

        return Truncate(string.Join(" ", parts), 1000)!;
    }

    private Task<Quiz?> LoadQuizAsync(Guid quizId, bool tracking, CancellationToken cancellationToken)
    {
        var query = context.Quizzes
            .Include(q => q.Owner)
            .Include(q => q.Sections)
            .ThenInclude(s => s.Questions)
            .Include(q => q.Sections)
            .ThenInclude(s => s.TriviaQuestions);

        return (tracking ? query : query.AsNoTracking())
            .FirstOrDefaultAsync(q => q.Id == quizId, cancellationToken);
    }

    private async Task<ModerationContent> BuildContentAsync(Quiz quiz, CancellationToken cancellationToken)
    {
        var songIds = quiz.Sections.SelectMany(s => s.Questions).Select(q => q.SongId).Distinct().ToList();
        var songs = await context.Songs
            .AsNoTracking()
            .Where(s => songIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken)
            .ConfigureAwait(false);

        return ModerationContent.From(quiz, songs);
    }

    private async Task<WordListMatcher> BuildMatcherAsync(CancellationToken cancellationToken)
    {
        var terms = await context.ModerationTerms
            .AsNoTracking()
            .Select(t => new { t.Term, t.Kind })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var deny = ModerationWordLists.Deny
            .Concat(terms.Where(t => t.Kind == ModerationTermKind.Deny).Select(t => new ModerationTermEntry(t.Term, "custom")));
        var allow = ModerationWordLists.Allow
            .Concat(terms.Where(t => t.Kind == ModerationTermKind.Allow).Select(t => new ModerationTermEntry(t.Term, "allow")));

        return new WordListMatcher(deny, allow);
    }

    private static ModerationAiRequest BuildAiRequest(ModerationContent content, IReadOnlyList<WordListHit> hits, string ownerLanguage) =>
        new()
        {
            Fields = content.Fields.Select(f => new KeyValuePair<string, string>(f.Name, f.Text)).ToList(),
            Songs = content.Songs.Select(s => new KeyValuePair<string, string>(s.Question, $"{s.Artist} – {s.Title}")).ToList(),
            WordListHints = hits
                .Select(h => $"{h.Field}: \"{h.Matched}\" ({h.Category}{(h.InSongMetadata ? ", also in the linked song's title/artist" : string.Empty)})")
                .Distinct()
                .Take(30)
                .ToList(),
            OwnerLanguage = ownerLanguage
        };

    private static string? Truncate(string? value, int max) =>
        value is null || value.Length <= max ? value : value[..max];

    [LoggerMessage(Level = LogLevel.Information, Message = "Moderation skipped for quiz {QuizId}: no longer pending")]
    private static partial void LogSkipped(ILogger logger, Guid quizId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI moderation failed for quiz {QuizId}: {Error}. The quiz goes to a human.")]
    private static partial void LogAiFailed(ILogger logger, Guid quizId, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Moderated quiz {QuizId} in {Mode} mode: {Decision}, action {Action}, {HitCount} word-list hits, AI confidence {Confidence}")]
    private static partial void LogReviewed(ILogger logger, Guid quizId, ModerationMode mode, ModerationDecision decision, ModerationAction action, int hitCount, double? confidence);
}
