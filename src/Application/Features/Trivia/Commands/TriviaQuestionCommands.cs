using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Common.MultipleChoice;
using Application.Features.Quizzes;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Trivia.Commands;

/// <summary>Edits a trivia question: text, the correct answer and the three wrong ones.</summary>
public sealed record UpdateTriviaQuestionCommand : ICommand<QuestionDto>
{
    public required Guid Id { get; init; }
    public required string Text { get; init; }
    public required string CorrectAnswer { get; init; }
    public required IReadOnlyList<string> WrongAnswers { get; init; }
}

/// <summary>Replaces a trivia question with a new AI-written one. Counts toward the quiz's regeneration cap.</summary>
public sealed record RegenerateTriviaQuestionCommand : ICommand<QuestionDto>
{
    public required Guid Id { get; init; }
}

public sealed record DeleteTriviaQuestionCommand : ICommand
{
    public required Guid Id { get; init; }
}

/// <summary>Sets the order of a section's trivia questions. Must list exactly the section's questions.</summary>
public sealed record ReorderTriviaQuestionsCommand : ICommand
{
    public required Guid SectionId { get; init; }
    public required IReadOnlyList<Guid> QuestionIds { get; init; }
}

/// <summary>Loads a trivia question with its quiz, and checks the caller may edit it (owner or admin).</summary>
internal static class TriviaQuestionAccess
{
    public static async Task<Result<(TriviaQuestion Question, Section Section, Quiz Quiz)>> LoadForEditAsync(
        IApplicationDbContext context,
        ICurrentUser currentUser,
        Guid questionId,
        CancellationToken cancellationToken)
    {
        var question = await context.TriviaQuestions
            .Include(q => q.Section!)
            .ThenInclude(s => s.Quizzes)
            .FirstOrDefaultAsync(q => q.Id == questionId, cancellationToken)
            .ConfigureAwait(false);
        if (question?.Section is null)
        {
            return Result.Failure<(TriviaQuestion, Section, Quiz)>(QuestionErrors.NotFound);
        }

        var quiz = currentUser.IsAdmin
            ? question.Section.Quizzes.FirstOrDefault()
            : question.Section.Quizzes.FirstOrDefault(q => q.OwnerId is not null && q.OwnerId == currentUser.UserId);
        if (quiz is null)
        {
            return Result.Failure<(TriviaQuestion, Section, Quiz)>(QuestionErrors.NotAuthorized);
        }

        return (question, question.Section, quiz);
    }
}

internal sealed class UpdateTriviaQuestionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<UpdateTriviaQuestionCommand, QuestionDto>
{
    public async Task<Result<QuestionDto>> Handle(UpdateTriviaQuestionCommand command, CancellationToken cancellationToken = default)
    {
        var valid = TriviaQuestionRules.Validate(command.Text, command.CorrectAnswer, command.WrongAnswers);
        if (valid is null)
        {
            return Result.Failure<QuestionDto>(TriviaErrors.InvalidQuestion);
        }

        var loaded = await TriviaQuestionAccess.LoadForEditAsync(context, currentUser, command.Id, cancellationToken).ConfigureAwait(false);
        if (loaded.IsFailure)
        {
            return Result.Failure<QuestionDto>(loaded.ApplicationError);
        }

        var (question, _, quiz) = loaded.Value;
        QuizModeration.RequireReapprovalAfterOwnerEdit([quiz], currentUser);
        Apply(question, valid);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache([quiz], cacheInvalidation);

        return TriviaQuestionMapping.ToDto(question);
    }

    internal static void Apply(TriviaQuestion question, ValidTriviaQuestion valid)
    {
        question.Text = valid.Text;
        question.CorrectAnswer = valid.CorrectAnswer;
        question.WrongAnswer1 = valid.WrongAnswers[0];
        question.WrongAnswer2 = valid.WrongAnswers[1];
        question.WrongAnswer3 = valid.WrongAnswers[2];
    }
}

internal sealed class RegenerateTriviaQuestionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IAiService aiService,
    IQuizSettings quizSettings,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<RegenerateTriviaQuestionCommand, QuestionDto>
{
    public async Task<Result<QuestionDto>> Handle(RegenerateTriviaQuestionCommand command, CancellationToken cancellationToken = default)
    {
        var loaded = await TriviaQuestionAccess.LoadForEditAsync(context, currentUser, command.Id, cancellationToken).ConfigureAwait(false);
        if (loaded.IsFailure)
        {
            return Result.Failure<QuestionDto>(loaded.ApplicationError);
        }

        var (question, section, quiz) = loaded.Value;
        var cap = quizSettings.RegenerationCap;
        if (quiz.RegenerationsUsed >= cap)
        {
            return Result.Failure<QuestionDto>(QuizErrors.RegenerationLimitReached);
        }

        // Reserve a slot atomically before the (slow, paid) AI call, as for song questions.
        var reserved = await context.Quizzes
            .Where(q => q.Id == quiz.Id && q.RegenerationsUsed < cap)
            .ExecuteUpdateAsync(setters => setters.SetProperty(q => q.RegenerationsUsed, q => q.RegenerationsUsed + 1), cancellationToken)
            .ConfigureAwait(false);
        if (reserved == 0)
        {
            return Result.Failure<QuestionDto>(QuizErrors.RegenerationLimitReached);
        }

        var otherQuestions = await context.TriviaQuestions
            .AsNoTracking()
            .Where(q => q.Section!.Quizzes.Any(z => z.Id == quiz.Id) && q.Id != question.Id)
            .Select(q => q.Text)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Result<TriviaQuestionInformation> generated;
        try
        {
            generated = await aiService
                .GenerateSingleTriviaQuestionAsync(quiz.Topic ?? quiz.Title, section.Title, question.Text, otherQuestions, quiz.Style)
                .ConfigureAwait(false);
        }
        catch
        {
            await ReleaseSlotAsync(quiz.Id).ConfigureAwait(false);
            throw;
        }

        var valid = generated.IsSuccess ? TriviaQuestionRules.Validate(generated.Value) : null;
        if (valid is null)
        {
            // Only successful regenerations count toward the cap.
            await ReleaseSlotAsync(quiz.Id).ConfigureAwait(false);
            return Result.Failure<QuestionDto>(generated.IsFailure ? generated.ApplicationError : TriviaErrors.InvalidQuestion);
        }

        QuizModeration.RequireReapprovalAfterOwnerEdit([quiz], currentUser);
        UpdateTriviaQuestionCommandHandler.Apply(question, valid);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache([quiz], cacheInvalidation);

        return TriviaQuestionMapping.ToDto(question);
    }

    private Task<int> ReleaseSlotAsync(Guid quizId) =>
        context.Quizzes
            .Where(q => q.Id == quizId && q.RegenerationsUsed > 0)
            .ExecuteUpdateAsync(setters => setters.SetProperty(q => q.RegenerationsUsed, q => q.RegenerationsUsed - 1));
}

internal sealed class DeleteTriviaQuestionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<DeleteTriviaQuestionCommand>
{
    public async Task<Result> Handle(DeleteTriviaQuestionCommand command, CancellationToken cancellationToken = default)
    {
        var loaded = await TriviaQuestionAccess.LoadForEditAsync(context, currentUser, command.Id, cancellationToken).ConfigureAwait(false);
        if (loaded.IsFailure)
        {
            return Result.Failure(loaded.ApplicationError);
        }

        var (question, _, quiz) = loaded.Value;
        QuizModeration.RequireReapprovalAfterOwnerEdit([quiz], currentUser);
        context.TriviaQuestions.Remove(question);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache([quiz], cacheInvalidation);

        return Result.Success();
    }
}

internal sealed class ReorderTriviaQuestionsCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<ReorderTriviaQuestionsCommand>
{
    public async Task<Result> Handle(ReorderTriviaQuestionsCommand command, CancellationToken cancellationToken = default)
    {
        var section = await context.Sections
            .Include(s => s.TriviaQuestions)
            .Include(s => s.Quizzes)
            .FirstOrDefaultAsync(s => s.Id == command.SectionId, cancellationToken)
            .ConfigureAwait(false);
        if (section is null)
        {
            return Result.Failure(SectionErrors.NotFound);
        }

        var quiz = currentUser.IsAdmin
            ? section.Quizzes.FirstOrDefault()
            : section.Quizzes.FirstOrDefault(q => q.OwnerId is not null && q.OwnerId == currentUser.UserId);
        if (quiz is null)
        {
            return Result.Failure(QuestionErrors.NotAuthorized);
        }

        var ids = command.QuestionIds ?? [];
        var existing = section.TriviaQuestions.ToDictionary(q => q.Id);
        if (ids.Count != existing.Count || ids.Distinct().Count() != ids.Count || ids.Any(id => !existing.ContainsKey(id)))
        {
            return Result.Failure(TriviaErrors.InvalidQuestion);
        }

        for (var i = 0; i < ids.Count; i++)
        {
            existing[ids[i]].Order = i;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache([quiz], cacheInvalidation);
        return Result.Success();
    }
}
