using Application.Common.MultipleChoice;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.MultipleChoice;

public sealed class MultipleChoiceRulesTests
{
    [Fact]
    public void Arrange_KeepsAllFourOptionsAndPointsAtTheCorrectOne()
    {
        var id = Guid.NewGuid();

        var arranged = MultipleChoiceRules.Arrange(id, "Stockholm", ["Göteborg", "Malmö", "Uppsala"]);

        arranged.Options.Should().BeEquivalentTo(["Stockholm", "Göteborg", "Malmö", "Uppsala"]);
        arranged.CorrectOption.Should().Be("Stockholm");
    }

    [Fact]
    public void Arrange_IsTheSameEveryTimeForTheSameQuestion()
    {
        var id = Guid.NewGuid();

        var first = MultipleChoiceRules.Arrange(id, "A", ["B", "C", "D"]);
        var second = MultipleChoiceRules.Arrange(id, "A", ["B", "C", "D"]);

        second.Options.Should().Equal(first.Options);
        second.CorrectIndex.Should().Be(first.CorrectIndex);
    }

    [Fact]
    public void Arrange_PutsTheCorrectAnswerInDifferentPlacesAcrossQuestions()
    {
        var positions = Enumerable.Range(0, 40)
            .Select(_ => MultipleChoiceRules.Arrange(Guid.NewGuid(), "A", ["B", "C", "D"]).CorrectIndex)
            .Distinct()
            .Count();

        positions.Should().BeGreaterThan(1);
    }

    [Fact]
    public void Arrange_RequiresExactlyThreeWrongOptions()
    {
        var act = () => MultipleChoiceRules.Arrange(Guid.NewGuid(), "A", ["B", "C"]);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(3, true)]
    [InlineData(-1, false)]
    [InlineData(4, false)]
    [InlineData(null, false)]
    public void IsValidChoice(int? choice, bool expected) =>
        MultipleChoiceRules.IsValidChoice(choice).Should().Be(expected);
}
