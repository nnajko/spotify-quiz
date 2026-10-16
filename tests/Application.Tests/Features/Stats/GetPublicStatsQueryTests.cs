using Application.Common.Constants;
using Application.Common.Interfaces;
using Application.Features.Stats.Queries;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using NSubstitute;

using Xunit;

namespace Application.Tests.Features.Stats;

public sealed class GetPublicStatsQueryTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly ICacheService _cache = Substitute.For<ICacheService>();

    [Fact]
    public async Task Handle_CountsQuizzesAndPlays_AndCachesTheResult()
    {
        var quiz = new Quiz { Title = "Quiz", Description = "D", DecisiveQuestion = "Q", DecisiveAnswer = "A" };
        _context.Quizzes.Add(quiz);
        _context.Quizzes.Add(new Quiz { Title = "Quiz 2", Description = "D", DecisiveQuestion = "Q", DecisiveAnswer = "A" });
        for (var i = 0; i < 3; i++)
        {
            _context.QuizPlaySessions.Add(new QuizPlaySession
            {
                QuizId = quiz.Id,
                Mode = QuizPlayMode.Solo,
                StartedAt = DateTimeOffset.UtcNow
            });
        }
        await _context.SaveChangesAsync();

        var handler = new GetPublicStatsQueryHandler(_context, _cache);
        var result = await handler.Handle(new GetPublicStatsQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new PublicStatsDto(QuizzesCreated: 2, Plays: 3));
        _cache.Received(1).SetValue(CacheKeys.PublicStats, result.Value, Arg.Any<TimeSpan?>());
    }

    [Fact]
    public async Task Handle_ReturnsTheCachedValue_WithoutQueryingAgain()
    {
        var cached = new PublicStatsDto(1234, 5678);
        _cache.GetValue<PublicStatsDto>(CacheKeys.PublicStats).Returns(cached);

        var result = await new GetPublicStatsQueryHandler(_context, _cache).Handle(new GetPublicStatsQuery());

        result.Value.Should().BeSameAs(cached);
        _cache.DidNotReceiveWithAnyArgs().SetValue<PublicStatsDto>(default!, default!, default);
    }

    public void Dispose() => _context.Dispose();
}
