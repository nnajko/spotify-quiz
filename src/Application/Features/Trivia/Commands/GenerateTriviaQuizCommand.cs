using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Moderation.Text;
using Application.Features.Quizzes.Commands;

using Domain.Common;
using Domain.Entities;
using Domain.Enums;

using FluentValidation;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Trivia.Commands;

/// <summary>
/// Starts generating a trivia quiz (frågesport) on a topic. Costs one credit like a music quiz
/// (admins and backoffice generations are free), and runs in the same background job, so the
/// usual progress and "ready" notification work unchanged.
/// </summary>
public sealed record GenerateTriviaQuizCommand : ICommand<JobInstance>
{
    public const int MinTopicLength = 2;

    /// <summary>Trivia is always written in the hardest style: easy multiple-choice questions aren't fun.</summary>
    public const QuizStyle TriviaStyle = QuizStyle.Nerdy;

    public required string Topic { get; init; }

    /// <summary>Number of questions: Short 10, Medium 15, Long 25. Null means the tier default.</summary>
    public QuizLength? Length { get; init; }
    public string? Theme { get; init; }

    /// <summary>Admin only, as for music quizzes.</summary>
    public string? PromptGuidance { get; init; }
    public string? AddToSeason { get; init; }
    public bool PublishImmediately { get; init; }
    public bool SystemOwned { get; init; }

    public bool UsesAdminOptions =>
        !string.IsNullOrWhiteSpace(PromptGuidance) || !string.IsNullOrWhiteSpace(AddToSeason) || PublishImmediately || SystemOwned;
}

internal sealed class GenerateTriviaQuizCommandValidator : AbstractValidator<GenerateTriviaQuizCommand>
{
    public GenerateTriviaQuizCommandValidator()
    {
        RuleFor(x => x.Topic)
            .Must(t => (t?.Trim().Length ?? 0) is >= GenerateTriviaQuizCommand.MinTopicLength and <= Quiz.TopicMaxLength)
            .WithErrorCode(TriviaErrors.InvalidTopic.Code)
            .WithMessage(TriviaErrors.InvalidTopic.Message);
        RuleFor(x => x.Length).IsInEnum().When(x => x.Length is not null);
        RuleFor(x => x.PromptGuidance).MaximumLength(Quiz.GenerationGuidanceMaxLength);
    }
}

internal sealed class GenerateTriviaQuizCommandHandler(
    IApplicationDbContext context,
    IJobTrigger jobTrigger,
    ICurrentUser currentUser,
    ICreditService creditService,
    IJobStatusService jobStatusService
) : ICommandHandler<GenerateTriviaQuizCommand, JobInstance>
{
    private const int RateLimitMinutes = 30;

    public async Task<Result<JobInstance>> Handle(GenerateTriviaQuizCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<JobInstance>(UserErrors.Unauthorized);
        }

        var isAdmin = currentUser.IsAdmin;
        if (command.UsesAdminOptions && !isAdmin)
        {
            return Result.Failure<JobInstance>(UserErrors.NotAuthorized);
        }

        var topic = command.Topic.Trim();
        if (await IsBlockedTopicAsync(topic, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<JobInstance>(TriviaErrors.TopicNotAllowed);
        }

        if (!isAdmin)
        {
            var canGenerate = await creditService.CanGenerateQuizAsync(userId, RateLimitMinutes, cancellationToken).ConfigureAwait(false);
            if (canGenerate.IsFailure)
            {
                return Result.Failure<JobInstance>(canGenerate.ApplicationError);
            }
        }

        // Same lengths and free-tier cap as music quizzes (a "song" is a question here).
        var maxQuestions = isAdmin
            ? QuizSongLimits.PaidTierMax
            : await creditService.GetMaxSongsPerQuizAsync(userId, cancellationToken).ConfigureAwait(false);
        var questionCount = GenerateQuizCommand.TargetSongCount(command.Length, maxQuestions);

        var quizId = Guid.NewGuid();
        if (!isAdmin)
        {
            var useCredit = await creditService.UseCreditAsync(userId, quizId, RateLimitMinutes, cancellationToken).ConfigureAwait(false);
            if (useCredit.IsFailure)
            {
                return Result.Failure<JobInstance>(useCredit.ApplicationError);
            }
        }

        string jobKey;
        try
        {
            await jobStatusService.SetStatusAsync(quizId, userId, cancellationToken).ConfigureAwait(false);
            Guid? ownerId = command.SystemOwned ? null : userId;
            jobKey = await jobTrigger
                .TriggerGenerateTriviaQuizJob(quizId, topic, questionCount, ownerId, GenerateTriviaQuizCommand.TriviaStyle, BuildExtras(command, userId))
                .ConfigureAwait(false);
        }
        catch
        {
            // No job will run, and without a status row the sweeper can't refund it.
            if (!isAdmin)
            {
                await creditService.RefundCreditAsync(userId, quizId, CancellationToken.None).ConfigureAwait(false);
            }

            throw;
        }

        return new JobInstance { Identifier = jobKey, QuizId = quizId };
    }

    /// <summary>The topic goes into the prompt, so it gets the same word list as everything else.</summary>
    private async Task<bool> IsBlockedTopicAsync(string topic, CancellationToken cancellationToken)
    {
        var terms = await context.ModerationTerms.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        var matcher = new WordListMatcher(
            ModerationWordLists.Deny.Concat(terms.Where(t => t.Kind == ModerationTermKind.Deny).Select(t => new ModerationTermEntry(t.Term, "custom"))),
            ModerationWordLists.Allow.Concat(terms.Where(t => t.Kind == ModerationTermKind.Allow).Select(t => new ModerationTermEntry(t.Term, "allow"))));
        return matcher.FindHits([new ModerationField("topic", topic)]).Count > 0;
    }

    private static QuizGenerationExtras? BuildExtras(GenerateTriviaQuizCommand command, Guid userId)
    {
        var theme = SeasonCatalog.Find(command.Theme)?.Slug;
        var guidance = string.IsNullOrWhiteSpace(command.PromptGuidance) ? null : command.PromptGuidance.Trim();
        var season = SeasonCatalog.Find(command.AddToSeason)?.Slug;
        if (theme is null && guidance is null && season is null && !command.PublishImmediately)
        {
            return null;
        }

        return new QuizGenerationExtras
        {
            Theme = theme,
            PromptGuidance = guidance,
            AddToSeason = season,
            PublishImmediately = command.PublishImmediately,
            ReviewerId = command.PublishImmediately ? userId : null
        };
    }
}
