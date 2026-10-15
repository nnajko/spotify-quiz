using Application.Common.Constants;
using Application.Common.Interfaces;
using Application.Features.QuizRatings.Commands;
using Application.Features.QuizRatings.Queries;
using Application.Features.Quizzes.Queries;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Infrastructure.Services;
using Infrastructure.Services.Cdn;

using NSubstitute;

using Xunit;

namespace Application.Tests.Features.Caching;

public sealed class CachingTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly MemoryCacheService _cache = new();

    public void Dispose()
    {
        _context.Dispose();
        _cache.Dispose();
    }

    private Quiz AddApprovedQuiz(int ratingCount = 0, double? ratingAverage = null)
    {
        var quiz = new Quiz
        {
            Title = "Svenska sommarhits",
            Description = "Beskrivning",
            DecisiveQuestion = "Q",
            DecisiveAnswer = "A",
            PublicationStatus = PublicationStatus.Approved,
            RatingCount = ratingCount,
            RatingAverage = ratingAverage
        };
        _context.Quizzes.Add(quiz);
        _context.SaveChanges();
        return quiz;
    }

    [Theory]
    [InlineData(1, 12, true)]
    [InlineData(5, 24, true)]
    [InlineData(6, 12, false)]
    [InlineData(1, 13, false)]
    public async Task PublicList_CachesOnlyFirstPagesInKnownSizes(int page, int pageSize, bool cached)
    {
        AddApprovedQuiz();
        var handler = new GetPublicQuizzesQueryHandler(_context, _cache);

        await handler.Handle(new GetPublicQuizzesQuery(page, pageSize));

        _cache.GetValue<PublicQuizzesResponse>(CacheKeys.PublicQuizzes(page, pageSize, null, "Latest"))
            .Should().Match<PublicQuizzesResponse?>(r => (r != null) == cached);
    }

    [Fact]
    public async Task PublicList_CapsHugePageNumbers()
    {
        AddApprovedQuiz();
        var handler = new GetPublicQuizzesQueryHandler(_context, _cache);

        var result = await handler.Handle(new GetPublicQuizzesQuery(int.MaxValue, 12));

        result.IsSuccess.Should().BeTrue();
        result.Value.Page.Should().Be(500);
    }

    [Fact]
    public async Task EngagementInvalidation_DropsTopRatedButKeepsLatest()
    {
        AddApprovedQuiz(ratingCount: 3, ratingAverage: 4);
        var handler = new GetPublicQuizzesQueryHandler(_context, _cache);
        await handler.Handle(new GetPublicQuizzesQuery(1, 12, Sort: PublicQuizSort.Latest));
        await handler.Handle(new GetPublicQuizzesQuery(1, 12, Sort: PublicQuizSort.TopRated));

        new CacheInvalidationService(_cache, NoOpCdnCacheInvalidator.Instance).InvalidateQuizEngagement(Guid.NewGuid());

        _cache.GetValue<PublicQuizzesResponse>(CacheKeys.PublicQuizzes(1, 12, null, "Latest")).Should().NotBeNull();
        _cache.GetValue<PublicQuizzesResponse>(CacheKeys.PublicQuizzes(1, 12, null, "TopRated")).Should().BeNull();
    }

    [Fact]
    public async Task RatingQuery_ReadsStoredAggregateAndOwnRating()
    {
        var quiz = AddApprovedQuiz(ratingCount: 4, ratingAverage: 4.25);
        var me = Guid.NewGuid();
        _context.QuizRatings.Add(new QuizRating { QuizId = quiz.Id, UserId = me, Stars = 5 });
        await _context.SaveChangesAsync();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.UserId.Returns(me);

        var result = await new GetQuizRatingQueryHandler(_context, currentUser).Handle(new GetQuizRatingQuery { QuizId = quiz.Id });

        result.Value.Count.Should().Be(4, "the denormalized count is the source of truth");
        result.Value.Average.Should().Be(4.25);
        result.Value.MyStars.Should().Be(5);
    }

    [Fact]
    public async Task RateQuiz_UpdatesAggregateFromDatabase()
    {
        var quiz = AddApprovedQuiz();
        foreach (var stars in new[] { 2, 4 })
        {
            _context.QuizRatings.Add(new QuizRating { QuizId = quiz.Id, UserId = Guid.NewGuid(), Stars = stars });
        }
        await _context.SaveChangesAsync();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.UserId.Returns(Guid.NewGuid());
        var invalidation = Substitute.For<ICacheInvalidationService>();

        var result = await new RateQuizCommandHandler(_context, currentUser, invalidation)
            .Handle(new RateQuizCommand { QuizId = quiz.Id, Stars = 3 });

        result.Value.Count.Should().Be(3);
        result.Value.Average.Should().Be(3);
        quiz.RatingCount.Should().Be(3);
        quiz.RatingAverage.Should().Be(3);
        invalidation.Received(1).InvalidateQuizEngagement(quiz.Id);
        invalidation.DidNotReceive().InvalidatePublicQuizzes();
    }

    [Fact]
    public void QuizInvalidation_AlsoDropsSeasonsAndProfiles()
    {
        _cache.SetValue(CacheKeys.SeasonQuizzes("julquiz"), new List<PublicQuizSummaryDto>());
        _cache.SetValue(CacheKeys.PublicProfile("niklas"), "profile");

        new CacheInvalidationService(_cache, NoOpCdnCacheInvalidator.Instance).InvalidateQuiz(Guid.NewGuid());

        _cache.GetValue<List<PublicQuizSummaryDto>>(CacheKeys.SeasonQuizzes("julquiz")).Should().BeNull();
        _cache.GetValue<string>(CacheKeys.PublicProfile("niklas")).Should().BeNull();
    }
}
