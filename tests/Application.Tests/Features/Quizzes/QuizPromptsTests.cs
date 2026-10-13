using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Infrastructure.Services;

using Xunit;

namespace Application.Tests.Features.Quizzes;

public sealed class QuizPromptsTests
{
    private static readonly Song[] Songs =
    [
        new() { Identifier = "1", Artist = "ABBA", Title = "Dancing Queen", Album = "Arrival", Year = 1976 },
        new() { Identifier = "2", Artist = "Robyn", Title = "Dancing On My Own", Album = "Body Talk", Year = 2010 }
    ];

    private static readonly DecisiveCategory Decisive = QuizPrompts.DecisiveCategories[0];

    private static readonly string[] StyleHeadings = ["STIL: FESTLIGT", "STIL: KLASSISKT", "STIL: NÖRDIGT"];

    [Theory]
    [InlineData(QuizStyle.Festive, "STIL: FESTLIGT")]
    [InlineData(QuizStyle.Classic, "STIL: KLASSISKT")]
    [InlineData(QuizStyle.Nerdy, "STIL: NÖRDIGT")]
    public void BuildQuizPrompt_ContainsInstructionsForTheChosenStyleOnly(QuizStyle style, string expectedHeading)
    {
        var prompt = QuizPrompts.BuildQuizPrompt(Songs, style, Decisive);

        prompt.Should().Contain(expectedHeading);
        foreach (var other in StyleHeadings.Where(h => h != expectedHeading))
        {
            prompt.Should().NotContain(other);
        }
    }

    [Fact]
    public void BuildQuizPrompt_Classic_HasDifficultyMixAndEasyOpener()
    {
        var prompt = QuizPrompts.BuildQuizPrompt(Songs, QuizStyle.Classic, Decisive);

        prompt.Should().Contain("30 % lätta, 50 % medelsvåra och 20 % svåra");
        prompt.Should().Contain("första frågan i varje sektion ska vara lätt");
    }

    [Fact]
    public void BuildQuizPrompt_KeepsCoreRulesAndListsEverySong()
    {
        var prompt = QuizPrompts.BuildQuizPrompt(Songs, QuizStyle.Classic, Decisive);

        prompt.Should().Contain($"exakt {Songs.Length}");
        prompt.Should().Contain("1-3 ord");
        prompt.Should().Contain("FAKTA FÖRST");
        prompt.Should().Contain("högst cirka 25 ord");
        prompt.Should().Contain("högst var femte fråga");
        prompt.Should().Contain($"ÄMNE FÖR DENNA GÅNG: {Decisive.Category}");
        prompt.Should().Contain("imagesearchkeywords");
        foreach (var song in Songs)
        {
            prompt.Should().Contain($"Id: {song.Id} | Artist: {song.Artist} | Titel: {song.Title} | År: {song.Year}");
        }
    }

    [Theory]
    [InlineData(QuizStyle.Festive, "STIL: FESTLIGT")]
    [InlineData(QuizStyle.Classic, "STIL: KLASSISKT")]
    [InlineData(QuizStyle.Nerdy, "STIL: NÖRDIGT")]
    public void BuildSingleQuestionPrompt_ContainsStyleAndPreviousQuestion(QuizStyle style, string expectedHeading)
    {
        var prompt = QuizPrompts.BuildSingleQuestionPrompt(
            Songs[0], "Svängiga 70-talet", "Disco", style, "Gammal fråga?", "Gammalt svar");

        prompt.Should().Contain(expectedHeading);
        prompt.Should().Contain("Gammal fråga?");
        prompt.Should().Contain("Artist: ABBA");
        prompt.Should().Contain("FAKTA FÖRST");
    }

    [Fact]
    public void BuildSingleQuestionPrompt_WithoutPreviousQuestion_HasNoAvoidanceClause()
    {
        var prompt = QuizPrompts.BuildSingleQuestionPrompt(
            Songs[0], "Svängiga 70-talet", "Disco", QuizStyle.Classic, previousQuestion: null, previousAnswer: null);

        prompt.Should().NotContain("GENERERA EN ANNAN FRÅGA");
    }
}
