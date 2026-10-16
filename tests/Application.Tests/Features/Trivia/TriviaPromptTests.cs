using FluentAssertions;

using Infrastructure.Services;

using Xunit;

namespace Application.Tests.Features.Trivia;

public sealed class TriviaPromptTests
{
    [Fact]
    public void QuizPrompt_IsAlwaysHard_AndAsksForSameTypeWrongOptions()
    {
        var prompt = QuizPrompts.BuildTriviaPrompt("Sverige", 15, QuizPrompts.DecisiveCategories[0]);

        prompt.Should().Contain("## SVÅRIGHETSGRAD: SVÅR");
        prompt.Should().Contain("allmänbildning");
        prompt.Should().Contain("samma storleksordning");
        prompt.Should().NotContain("## STIL:");
    }

    [Fact]
    public void QuizPrompt_KeepsTheAccuracyRules()
    {
        var prompt = QuizPrompts.BuildTriviaPrompt("Sverige", 15, QuizPrompts.DecisiveCategories[0]);

        prompt.Should().Contain("Bara väletablerade, kontrollerbara fakta");
        prompt.Should().Contain("Inga lurfrågor");
        prompt.Should().Contain("Inga frågor om \"nuvarande\"");
    }

    [Fact]
    public void SingleQuestionPrompt_IsHardToo()
    {
        var prompt = QuizPrompts.BuildSingleTriviaQuestionPrompt("Sverige", "Kungar", "Vem var kung 1611?", ["Fråga A"]);

        prompt.Should().Contain("## SVÅRIGHETSGRAD: SVÅR");
        prompt.Should().Contain("storleksordning");
    }
}
