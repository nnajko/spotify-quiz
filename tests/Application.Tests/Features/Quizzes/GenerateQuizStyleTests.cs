using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Infrastructure.Services;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using SharedKernel;

using Xunit;

namespace Application.Tests.Features.Quizzes;

public sealed class GenerateQuizStyleTests
{
    [Theory]
    [InlineData(QuizStyle.Festive)]
    [InlineData(QuizStyle.Classic)]
    [InlineData(QuizStyle.Nerdy)]
    public async Task GenerateQuizWithIdAsync_PassesStyleToAiAndStoresItOnTheQuiz(QuizStyle style)
    {
        var song = new Song { Identifier = "1", Artist = "ABBA", Title = "Dancing Queen", Album = "Arrival", Year = 1976 };
        var aiService = Substitute.For<IAiService>();
        aiService.GetQuizInformationAsync(Arg.Any<Song[]>(), Arg.Any<QuizStyle>())
            .Returns(Result.Success(new QuizInformation
            {
                Title = "Quiz",
                Description = "Beskrivning",
                DecisiveQuestion = "Hur många?",
                DecisiveAnswer = "12",
                ImageSearchKeywords = "disco",
                Sections =
                [
                    new SectionInformation
                    {
                        Title = "Sektion",
                        Description = "Tema",
                        Questions = [new QuestionInformation { Id = song.Id.ToString(), Question = "Fråga?", Answer = "Svar" }]
                    }
                ]
            }));
        var imageSearch = Substitute.For<IImageSearchService>();
        var generateQuiz = new GenerateQuiz(aiService, imageSearch, NullLogger<GenerateQuiz>.Instance);

        var result = await generateQuiz.GenerateQuizWithIdAsync(Guid.NewGuid(), [song], ownerId: null, rounds: null, style);

        result.IsSuccess.Should().BeTrue();
        result.Value.Style.Should().Be(style);
        await aiService.Received(1).GetQuizInformationAsync(Arg.Any<Song[]>(), style);
    }
}
