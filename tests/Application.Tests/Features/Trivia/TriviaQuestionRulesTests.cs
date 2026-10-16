using Application.Features.Trivia;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Trivia;

public sealed class TriviaQuestionRulesTests
{
    [Fact]
    public void Validate_AcceptsOneCorrectAndThreeDistinctWrongAnswers()
    {
        var valid = TriviaQuestionRules.Validate("  Vilken är  Sveriges huvudstad? ", " Stockholm ", ["Göteborg", "Malmö", " Uppsala"]);

        valid.Should().NotBeNull();
        valid!.Text.Should().Be("Vilken är Sveriges huvudstad?");
        valid.CorrectAnswer.Should().Be("Stockholm");
        valid.WrongAnswers.Should().Equal("Göteborg", "Malmö", "Uppsala");
    }

    [Fact]
    public void Validate_RejectsAWrongAnswerThatEqualsTheCorrectOne() =>
        TriviaQuestionRules.Validate("Vilken är Sveriges huvudstad?", "Stockholm", ["Göteborg", "STOCKHOLM", "Malmö"])
            .Should().BeNull();

    [Fact]
    public void Validate_RejectsDuplicateWrongAnswers() =>
        TriviaQuestionRules.Validate("Vilken är Sveriges huvudstad?", "Stockholm", ["Malmö", "malmö", "Uppsala"])
            .Should().BeNull();

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Validate_RequiresExactlyThreeWrongAnswers(int count) =>
        TriviaQuestionRules.Validate("Vilken är Sveriges huvudstad?", "Stockholm", [.. Enumerable.Range(0, count).Select(i => $"Stad {i}")])
            .Should().BeNull();

    [Theory]
    [InlineData("", "Stockholm")]
    [InlineData("Kort", "Stockholm")]
    [InlineData("Vilken är Sveriges huvudstad?", " ")]
    public void Validate_RejectsMissingTextOrAnswer(string text, string correct) =>
        TriviaQuestionRules.Validate(text, correct, ["Göteborg", "Malmö", "Uppsala"]).Should().BeNull();

    [Fact]
    public void Validate_RejectsAnEmptyWrongAnswer() =>
        TriviaQuestionRules.Validate("Vilken är Sveriges huvudstad?", "Stockholm", ["Göteborg", "", "Uppsala"]).Should().BeNull();
}
