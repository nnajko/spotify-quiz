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

public sealed class GetQuizzesQueryHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly ICurrentUser _currentUser;
    private readonly GetQuizzesQueryHandler _handler;

    public GetQuizzesQueryHandlerTests()
    {
        _context = MockDbContext.Create();
        _currentUser = Substitute.For<ICurrentUser>();
        _handler = new GetQuizzesQueryHandler(_context, _currentUser);
    }

    private async Task AddQuizAsync(string title, Guid? ownerId)
    {
        _context.Quizzes.Add(new Quiz
        {
            Title = title,
            Description = "Description",
            DecisiveQuestion = "Question",
            DecisiveAnswer = "Answer",
            OwnerId = ownerId,
            PublicationStatus = PublicationStatus.Approved
        });
        await _context.SaveChangesAsync().ConfigureAwait(false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_ReturnsOnlyTheCallersOwnQuizzes_ForUsersAndAdmins(bool isAdmin)
    {
        var me = Guid.NewGuid();
        await AddQuizAsync("Mine", me);
        await AddQuizAsync("Someone else's", Guid.NewGuid());
        await AddQuizAsync("Quizlas", ownerId: null);
        _currentUser.UserId.Returns(me);
        _currentUser.IsAdmin.Returns(isAdmin);

        var result = await _handler.Handle(new GetQuizzesQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(q => q.Title).Should().Equal("Mine");
    }

    [Fact]
    public async Task Handle_WhenAnonymous_ReturnsNotAuthorized()
    {
        _currentUser.UserId.Returns((Guid?)null);

        var result = await _handler.Handle(new GetQuizzesQuery());

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(UserErrors.NotAuthorized);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
