using Application.Common.Models;

using FluentAssertions;

using Infrastructure.Services;

using Xunit;

namespace Application.Tests.Features.Quizzes;

public sealed class GroupIntoRoundsTests
{
    private static QuestionInformation Q(Guid songId, string text) =>
        new() { Id = songId.ToString(), Question = text, Answer = text + "-answer" };

    [Fact]
    public void GroupIntoRounds_UsesRoundTitlesAndOrder_KeepingGeneratedQuestions()
    {
        var a1 = Guid.NewGuid();
        var a2 = Guid.NewGuid();
        var b1 = Guid.NewGuid();
        var generated = new[]
        {
            new SectionInformation { Title = "AI section 1", Description = "x", Questions = [Q(b1, "qb1"), Q(a2, "qa2")] },
            new SectionInformation { Title = "AI section 2", Description = "y", Questions = [Q(a1, "qa1"), new() { Id = "not-a-guid", Question = "?", Answer = "?" }] }
        };
        var rounds = new[]
        {
            new QuizRound("Rock", [a1, a2]),
            new QuizRound("Pop", [b1])
        };

        var sections = GenerateQuiz.GroupIntoRounds(generated, rounds);

        sections.Select(s => s.Title).Should().Equal("Rock", "Pop");
        sections[0].Questions.Select(q => q.Question).Should().Equal("qa1", "qa2");
        sections[1].Questions.Select(q => q.Question).Should().Equal("qb1");
        sections.Should().OnlyContain(s => s.Description.Length == 0);
    }

    [Fact]
    public void GroupIntoRounds_SkipsRoundsWithoutGeneratedQuestions()
    {
        var a1 = Guid.NewGuid();
        var generated = new[] { new SectionInformation { Title = "AI", Description = "", Questions = [Q(a1, "qa1")] } };
        var rounds = new[] { new QuizRound("Rock", [a1]), new QuizRound("Empty", [Guid.NewGuid()]) };

        GenerateQuiz.GroupIntoRounds(generated, rounds).Select(s => s.Title).Should().Equal("Rock");
    }
}
