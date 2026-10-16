using Application.Common.Interfaces;
using Application.Features.Quizzes.Queries;
using Application.Features.Seasons.Queries;
using Application.Features.Users.Queries;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using NSubstitute;

using Xunit;

namespace Application.Tests.Features.Quizzes.Queries;

/// <summary>
/// Quizzes owned by an admin account are publicly credited to Quizlas, like ownerless quizzes,
/// while the admin keeps owning them.
/// </summary>
public sealed class QuizlasAttributionTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly User _admin;
    private readonly User _user;
    private readonly Quiz _adminQuiz;
    private readonly Quiz _userQuiz;

    public QuizlasAttributionTests()
    {
        _admin = new User
        {
            Email = "admin@example.com",
            PasswordHash = "hash",
            FirstName = "Niklas",
            LastName = "Admin",
            Username = "niklas",
            Role = UserRole.Admin
        };
        _user = new User
        {
            Email = "anna@example.com",
            PasswordHash = "hash",
            FirstName = "Anna",
            LastName = "Andersson",
            Username = "anna"
        };
        _context.Users.AddRange(_admin, _user);
        _adminQuiz = AddQuiz("Admin quiz", _admin);
        _userQuiz = AddQuiz("User quiz", _user);
        _context.SeasonQuizzes.Add(new SeasonQuiz { SeasonSlug = "julquiz", QuizId = _adminQuiz.Id, SortOrder = 0, AddedOnUtc = DateTime.UtcNow });
        _context.SeasonQuizzes.Add(new SeasonQuiz { SeasonSlug = "julquiz", QuizId = _userQuiz.Id, SortOrder = 1, AddedOnUtc = DateTime.UtcNow });
        _context.SaveChanges();
    }

    private Quiz AddQuiz(string title, User owner)
    {
        var quiz = new Quiz
        {
            Title = title,
            Description = "Description",
            DecisiveQuestion = "Question",
            DecisiveAnswer = "Answer",
            OwnerId = owner.Id,
            Owner = owner,
            PublicationStatus = PublicationStatus.Approved
        };
        _context.Quizzes.Add(quiz);
        return quiz;
    }

    private static ICurrentUser As(Guid? userId, bool isAdmin = false)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.UserId.Returns(userId);
        currentUser.IsAdmin.Returns(isAdmin);
        return currentUser;
    }

    [Fact]
    public async Task Public_list_credits_admin_quizzes_to_Quizlas_and_keeps_other_creators()
    {
        var result = await new GetPublicQuizzesQueryHandler(_context, Substitute.For<ICacheService>())
            .Handle(new GetPublicQuizzesQuery());

        result.IsSuccess.Should().BeTrue();
        var admin = result.Value.Items.Single(q => q.Id == _adminQuiz.Id);
        admin.CreatorName.Should().Be(PublicQuizSummaryProjection.SystemQuizCreatorName);
        admin.CreatorUsername.Should().BeNull();
        var user = result.Value.Items.Single(q => q.Id == _userQuiz.Id);
        user.CreatorName.Should().Be("Anna Andersson");
        user.CreatorUsername.Should().Be("anna");
    }

    [Fact]
    public async Task Searching_for_the_admins_name_does_not_find_their_quizzes()
    {
        var result = await new GetPublicQuizzesQueryHandler(_context, Substitute.For<ICacheService>())
            .Handle(new GetPublicQuizzesQuery(Search: "Niklas"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Season_list_credits_admin_quizzes_to_Quizlas()
    {
        var result = await new GetSeasonQuizzesQueryHandler(_context, Substitute.For<ICacheService>())
            .Handle(new GetSeasonQuizzesQuery("julquiz"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Single(q => q.Id == _adminQuiz.Id).CreatorName.Should().Be(PublicQuizSummaryProjection.SystemQuizCreatorName);
        result.Value.Single(q => q.Id == _userQuiz.Id).CreatorName.Should().Be("Anna Andersson");
    }

    [Fact]
    public async Task Quiz_page_marks_admin_quiz_as_by_Quizlas_without_owner_credit()
    {
        var handler = new GetQuizQueryHandler(_context, Substitute.For<ICacheService>(), Substitute.For<IQuizSettings>(), As(null));

        var admin = await handler.Handle(new GetQuizQuery { Id = _adminQuiz.Id });
        var user = await handler.Handle(new GetQuizQuery { Id = _userQuiz.Id });

        admin.Value.IsByQuizlas.Should().BeTrue();
        admin.Value.OwnerUsername.Should().BeNull();
        admin.Value.OwnerDisplayName.Should().BeNull();
        user.Value.IsByQuizlas.Should().BeFalse();
        user.Value.OwnerUsername.Should().Be("anna");
        user.Value.OwnerDisplayName.Should().Be("Anna Andersson");
    }

    [Fact]
    public async Task Admin_still_owns_their_quizzes_in_my_quizzes()
    {
        var result = await new GetQuizzesQueryHandler(_context, As(_admin.Id, isAdmin: true)).Handle(new GetQuizzesQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(q => q.Id).Should().Equal(_adminQuiz.Id);
    }

    [Fact]
    public async Task Admin_profile_lists_no_quizzes_while_user_profile_is_unchanged()
    {
        var handler = new GetPublicProfileQueryHandler(_context, Substitute.For<ICacheService>());

        var admin = await handler.Handle(new GetPublicProfileQuery { Username = "niklas" });
        var user = await handler.Handle(new GetPublicProfileQuery { Username = "anna" });

        admin.Value.QuizCount.Should().Be(0);
        admin.Value.Quizzes.Should().BeEmpty();
        user.Value.QuizCount.Should().Be(1);
        user.Value.Quizzes.Single().Id.Should().Be(_userQuiz.Id);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
