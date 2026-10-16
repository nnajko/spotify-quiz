using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.LiveGames;
using Application.Features.Quizzes.Queries;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Party.Queries;

/// <summary>
/// A music quiz as a solo party round (multiple choice). Visible to the same people as the quiz
/// itself (<see cref="GetQuizQuery"/>). Solo party scores stay in the browser; they aren't
/// leaderboard scores, since the quiz leaderboard is for the classic mode.
/// </summary>
public sealed record GetPartyRoundQuery : IQuery<PartyRoundDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class GetPartyRoundQueryHandler(
    IQueryHandler<GetQuizQuery, QuizDto> getQuiz
) : IQueryHandler<GetPartyRoundQuery, PartyRoundDto>
{
    public async Task<Result<PartyRoundDto>> Handle(GetPartyRoundQuery query, CancellationToken cancellationToken = default)
    {
        var quizResult = await getQuiz.Handle(new GetQuizQuery { Id = query.QuizId }, cancellationToken).ConfigureAwait(false);
        if (quizResult.IsFailure)
        {
            return Result.Failure<PartyRoundDto>(quizResult.ApplicationError);
        }

        var quiz = quizResult.Value;
        if (LiveGameQuestionFactory.ResolveMode(quiz, LiveGameMode.Party) != LiveGameMode.Party)
        {
            return Result.Failure<PartyRoundDto>(LiveGameErrors.PartyNotForTrivia);
        }

        var built = LiveGameQuestionFactory.Build(quiz, LiveGameMode.Party);
        if (built.IsFailure)
        {
            return Result.Failure<PartyRoundDto>(built.ApplicationError);
        }

        var songsByQuestion = quiz.Sections
            .SelectMany(s => s.Questions)
            .Where(q => q.Song is not null)
            .ToDictionary(q => q.Id, q => q.Song!);

        return new PartyRoundDto
        {
            QuizId = quiz.Id,
            Title = quiz.Title,
            Questions = [.. built.Value.Select(q =>
            {
                var song = songsByQuestion[q.Id];
                return new PartyRoundQuestionDto
                {
                    QuestionId = q.Id,
                    SectionTitle = q.SectionTitle,
                    SectionIndex = q.SectionIndex,
                    Prompt = q.Prompt!.Value.ToString(),
                    Options = q.Choice!.Options,
                    CorrectIndex = q.Choice.CorrectIndex,
                    SongTitle = song.Title,
                    Artist = song.Artist,
                    PreviewUrl = song.PreviewUrl,
                    SpotifyId = song.Identifier
                };
            })]
        };
    }
}
