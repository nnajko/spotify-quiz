using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Features.Quizzes.Queries;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using NSubstitute;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Quizzes.Queries;

public sealed class GetQuizQueryHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly ICurrentUser _currentUser;
    private readonly GetQuizQueryHandler _handler;

    public GetQuizQueryHandlerTests()
    {
        _context = MockDbContext.Create();
        _currentUser = Substitute.For<ICurrentUser>();
        var quizSettings = Substitute.For<IQuizSettings>();
        _handler = new GetQuizQueryHandler(_context, Substitute.For<ICacheService>(), quizSettings, _currentUser);
    }

    private async Task<Quiz> AddQuizAsync(PublicationStatus status, Guid ownerId)
    {
        var quiz = new Quiz
        {
            Title = "Quiz",
            Description = "Description",
            DecisiveQuestion = "Question",
            DecisiveAnswer = "Answer",
            OwnerId = ownerId,
            PublicationStatus = status
        };
        _context.Quizzes.Add(quiz);
        await _context.SaveChangesAsync().ConfigureAwait(false);
        return quiz;
    }

    [Theory]
    [InlineData(PublicationStatus.Draft)]
    [InlineData(PublicationStatus.PendingApproval)]
    [InlineData(PublicationStatus.Rejected)]
    public async Task Handle_WhenQuizNotApprovedAndCallerIsNotOwner_ReturnsNotFound(PublicationStatus status)
    {
        var quiz = await AddQuizAsync(status, ownerId: Guid.NewGuid());
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await _handler.Handle(new GetQuizQuery { Id = quiz.Id });

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(QuizErrors.NotFound);
    }

    [Fact]
    public async Task Handle_WhenQuizNotApprovedAndAnonymous_ReturnsNotFound()
    {
        var quiz = await AddQuizAsync(PublicationStatus.Draft, ownerId: Guid.NewGuid());
        _currentUser.UserId.Returns((Guid?)null);

        var result = await _handler.Handle(new GetQuizQuery { Id = quiz.Id });

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenQuizNotApprovedAndCallerIsOwner_ReturnsQuiz()
    {
        var ownerId = Guid.NewGuid();
        var quiz = await AddQuizAsync(PublicationStatus.Draft, ownerId);
        _currentUser.UserId.Returns(ownerId);

        var result = await _handler.Handle(new GetQuizQuery { Id = quiz.Id });

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(quiz.Id);
    }

    [Fact]
    public async Task Handle_WhenQuizNotApprovedAndCallerIsAdmin_ReturnsQuiz()
    {
        var quiz = await AddQuizAsync(PublicationStatus.PendingApproval, ownerId: Guid.NewGuid());
        _currentUser.UserId.Returns(Guid.NewGuid());
        _currentUser.IsAdmin.Returns(true);

        var result = await _handler.Handle(new GetQuizQuery { Id = quiz.Id });

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenQuizApprovedAndAnonymous_ReturnsQuiz()
    {
        var quiz = await AddQuizAsync(PublicationStatus.Approved, ownerId: Guid.NewGuid());
        _currentUser.UserId.Returns((Guid?)null);

        var result = await _handler.Handle(new GetQuizQuery { Id = quiz.Id });

        result.IsSuccess.Should().BeTrue();
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
