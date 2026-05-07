using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Questions.Commands;

public sealed record RegenerateQuestionCommand : ICommand<QuestionDto>
{
    public required Guid Id { get; init; }
}

internal sealed class RegenerateQuestionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IAiService aiService,
    IQuizSettings quizSettings
) : ICommandHandler<RegenerateQuestionCommand, QuestionDto>
{
    public async Task<Result<QuestionDto>> Handle(RegenerateQuestionCommand command, CancellationToken cancellationToken = default)
    {
        var question = await context.Questions
            .Include(q => q.Sections)
                .ThenInclude(s => s.Quizzes)
            .FirstOrDefaultAsync(q => q.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (question is null)
        {
            return Result.Failure<QuestionDto>(QuestionErrors.NotFound);
        }

        // Pick the parent quiz (a question can technically belong to multiple sections, but in
        // practice it belongs to exactly one quiz via one section). Use the first quiz that is
        // either owned by the caller or — if admin — any quiz the question is in.
        var quiz = currentUser.IsAdmin
            ? question.Sections.SelectMany(s => s.Quizzes).FirstOrDefault()
            : question.Sections.SelectMany(s => s.Quizzes).FirstOrDefault(q => q.OwnerId == currentUser.UserId);

        if (quiz is null)
        {
            return Result.Failure<QuestionDto>(QuestionErrors.NotAuthorized);
        }

        if (quiz.RegenerationsUsed >= quizSettings.RegenerationCap)
        {
            return Result.Failure<QuestionDto>(QuizErrors.RegenerationLimitReached);
        }

        // The section the question belongs to — for prompt context.
        var section = question.Sections.First(s => s.Quizzes.Any(q => q.Id == quiz.Id));

        var song = await context.Songs.FirstOrDefaultAsync(s => s.Id == question.SongId, cancellationToken).ConfigureAwait(false);
        if (song is null)
        {
            return Result.Failure<QuestionDto>(SongErrors.NotFound);
        }

        var aiResult = await aiService
            .GenerateSingleQuestionAsync(
                song,
                section.Title,
                section.Description,
                previousQuestion: question.SongQuestion,
                previousAnswer: question.SongAnswer)
            .ConfigureAwait(false);

        if (aiResult.IsFailure)
        {
            return Result.Failure<QuestionDto>(aiResult.ApplicationError);
        }

        var entry = context.Questions.Entry(question);
        entry.CurrentValues.SetValues(new
        {
            SongQuestion = aiResult.Value.Question,
            SongAnswer = aiResult.Value.Answer
        });

        quiz.RegenerationsUsed += 1;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new QuestionDto
        {
            Id = question.Id,
            SongId = question.SongId,
            Question = aiResult.Value.Question,
            Answer = aiResult.Value.Answer,
            Song = new SongDto
            {
                Id = song.Id,
                Identifier = song.Identifier,
                Title = song.Title,
                Artist = song.Artist,
                Album = song.Album,
                Year = song.Year,
                PreviewUrl = song.PreviewUrl
            }
        };
    }
}
