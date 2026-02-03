using System.Collections.ObjectModel;

using Application.Common.Interfaces;

using Domain.Common;
using Domain.Entities;

using SharedKernel;

namespace Infrastructure.Services;

internal sealed class GenerateQuiz(
    IAiService aiService
)
{
    public async Task<Result<Quiz>> GenerateQuizWithIdAsync(Guid id, Song[] songs)
    {
        var quizInformationResult = await aiService.GetQuizInformationAsync(songs).ConfigureAwait(false);
        if (quizInformationResult.IsFailure)
        {
            return Result.Failure<Quiz>(new ApplicationError("GenerateQuizWithId.Null", "Null result from generation."));
        }

        var quiz = new Quiz
        {
            Id = id,
            Title = quizInformationResult.Value.Title,
            Description = quizInformationResult.Value.Description,
            DecisiveQuestion = quizInformationResult.Value.DecisiveQuestion,
            DecisiveAnswer = quizInformationResult.Value.DecisiveAnswer,
            Sections = new Collection<Section>(quizInformationResult.Value.Sections.Select(section =>
            {
                return new Section
                {
                    Title = section.Title,
                    Description = section.Description,
                    Questions = new Collection<Question>(section.Questions.Select(question => new Question
                    {
                        SongId = Guid.Parse(question.Id),
                        SongQuestion = question.Question,
                        SongAnswer = question.Answer
                    }).ToArray())
                };
            }).ToArray()) 
        };

        return quiz;
    }
}