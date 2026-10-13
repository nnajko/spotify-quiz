using System.Collections.ObjectModel;

using Application.Common.Interfaces;
using Application.Features.Quizzes.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Quizzes.Commands;

public sealed class RemixQuizCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly ICurrentUser _currentUser;
    private readonly IRateLimitService _rateLimitService;
    private readonly IQuizSettings _quizSettings;
    private readonly ICacheInvalidationService _cacheInvalidation;
    private readonly RemixQuizCommandHandler _handler;
    private readonly Guid _userId = Guid.NewGuid();

    public RemixQuizCommandHandlerTests()
    {
        _context = MockDbContext.Create();
        _currentUser = Substitute.For<ICurrentUser>();
        _currentUser.UserId.Returns(_userId);
        _rateLimitService = Substitute.For<IRateLimitService>();
        _rateLimitService.TryAcquire(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>()).Returns(true);
        _quizSettings = Substitute.For<IQuizSettings>();
        _quizSettings.RegenerationCap.Returns(5);
        _cacheInvalidation = Substitute.For<ICacheInvalidationService>();
        _handler = new RemixQuizCommandHandler(
            _context, _currentUser, _rateLimitService, _quizSettings, _cacheInvalidation,
            NullLogger<RemixQuizCommandHandler>.Instance);
    }

    private async Task<Quiz> SeedQuizAsync(PublicationStatus status, string title = "Original quiz", QuizStyle style = QuizStyle.Classic)
    {
        var songId = Guid.NewGuid();
        var quiz = new Quiz
        {
            Title = title,
            Description = "Description",
            DecisiveQuestion = "Decisive?",
            DecisiveAnswer = "Yes",
            OwnerId = Guid.NewGuid(),
            PublicationStatus = status,
            Style = style,
            CoverImageUrl = "https://images.unsplash.com/photo",
            Sections = new Collection<Section>([
                new Section
                {
                    Title = "Second", Description = "B", Order = 1,
                    Questions = new Collection<Question>([
                        new Question { SongId = songId, SongQuestion = "Q2", SongAnswer = "A2", Order = 0 }
                    ])
                },
                new Section
                {
                    Title = "First", Description = "A", Order = 0,
                    Questions = new Collection<Question>([
                        new Question { SongId = songId, SongQuestion = "Q1b", SongAnswer = "A1b", Order = 1 },
                        new Question { SongId = songId, SongQuestion = "Q1a", SongAnswer = "A1a", Order = 0 }
                    ])
                }
            ])
        };
        _context.Quizzes.Add(quiz);
        await _context.SaveChangesAsync().ConfigureAwait(false);
        return quiz;
    }

    [Fact]
    public async Task Handle_CopiesTheOriginalStyle()
    {
        var original = await SeedQuizAsync(PublicationStatus.Approved, style: QuizStyle.Nerdy);

        var result = await _handler.Handle(new RemixQuizCommand { QuizId = original.Id });

        result.IsSuccess.Should().BeTrue();
        var remix = await _context.Quizzes.AsNoTracking().SingleAsync(q => q.Id == result.Value.Id);
        remix.Style.Should().Be(QuizStyle.Nerdy);
    }

    [Fact]
    public async Task Handle_ApprovedQuiz_CreatesDraftDeepCopyOwnedByCurrentUser()
    {
        var original = await SeedQuizAsync(PublicationStatus.Approved);

        var result = await _handler.Handle(new RemixQuizCommand { QuizId = original.Id });

        result.IsSuccess.Should().BeTrue();
        var remix = await _context.Quizzes
            .Include(q => q.Sections).ThenInclude(s => s.Questions)
            .SingleAsync(q => q.Id == result.Value.Id);

        remix.OwnerId.Should().Be(_userId);
        remix.PublicationStatus.Should().Be(PublicationStatus.Draft);
        remix.OriginalQuizId.Should().Be(original.Id);
        remix.Title.Should().Be("Original quiz (remix)");
        remix.CoverImageUrl.Should().Be(original.CoverImageUrl);
        remix.RegenerationsUsed.Should().Be(5);

        var sections = remix.Sections.OrderBy(s => s.Order).ToList();
        sections.Select(s => s.Title).Should().Equal("First", "Second");
        sections[0].Questions.OrderBy(q => q.Order).Select(q => q.SongQuestion).Should().Equal("Q1a", "Q1b");

        // New rows, not shared with the original
        var originalSectionIds = original.Sections.Select(s => s.Id).ToHashSet();
        sections.Should().OnlyContain(s => !originalSectionIds.Contains(s.Id));

        (await _context.Quizzes.SingleAsync(q => q.Id == original.Id)).RemixCount.Should().Be(1);
    }

    [Theory]
    [InlineData(PublicationStatus.Draft)]
    [InlineData(PublicationStatus.PendingApproval)]
    [InlineData(PublicationStatus.Rejected)]
    public async Task Handle_NonApprovedQuiz_ReturnsNotFound(PublicationStatus status)
    {
        var original = await SeedQuizAsync(status);

        var result = await _handler.Handle(new RemixQuizCommand { QuizId = original.Id });

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(QuizErrors.NotFound);
        (await _context.Quizzes.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenRateLimited_ReturnsRemixRateLimited()
    {
        var original = await SeedQuizAsync(PublicationStatus.Approved);
        _rateLimitService.TryAcquire("remix", _userId.ToString(), Arg.Any<int>(), Arg.Any<int>()).Returns(false);

        var result = await _handler.Handle(new RemixQuizCommand { QuizId = original.Id });

        result.ApplicationError.Should().Be(QuizErrors.RemixRateLimited);
        (await _context.Quizzes.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Handle_Anonymous_ReturnsUnauthorized()
    {
        var original = await SeedQuizAsync(PublicationStatus.Approved);
        _currentUser.UserId.Returns((Guid?)null);

        var result = await _handler.Handle(new RemixQuizCommand { QuizId = original.Id });

        result.ApplicationError.Should().Be(UserErrors.Unauthorized);
    }

    [Fact]
    public void BuildTitle_LongTitle_TruncatesToColumnLimit()
    {
        var title = RemixQuizCommandHandler.BuildTitle(new string('x', 100));

        title.Length.Should().BeLessThanOrEqualTo(100);
        title.Should().EndWith(" (remix)");
    }

    public void Dispose() => _context.Dispose();
}
