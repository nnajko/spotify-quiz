using Application.Features.Users.Queries;
using Application.Tests.Features.DailyChallenges;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.Users.Queries;

public sealed class AdminGetUsersQueryTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly TestTimeProvider _time = new(Now);
    private readonly User _anna;
    private readonly User _bertil;
    private readonly User _admin;

    public AdminGetUsersQueryTests()
    {
        _anna = NewUser("anna@example.com", "Anna", "Andersson", Now.AddDays(-3), username: "annaquiz");
        _bertil = NewUser("bertil@example.com", "Bertil", "Berg", Now.AddDays(-2), verified: false, googleSubject: "g-1", passwordHash: User.UnusablePasswordHash);
        _admin = NewUser("boss@quizlas.se", "Cecilia", "Chef", Now.AddDays(-1), role: UserRole.Admin, googleSubject: "g-2");
        _context.Users.AddRange(_anna, _bertil, _admin);

        _context.Quizzes.AddRange(NewQuiz(_bertil.Id), NewQuiz(_bertil.Id), NewQuiz(_anna.Id));
        _context.Credits.AddRange(
            NewCredit(_anna.Id),
            NewCredit(_anna.Id, used: true),
            NewCredit(_anna.Id, expired: true));
        _context.CreditTransactions.Add(new CreditTransaction
        {
            UserId = _anna.Id,
            Type = CreditTransactionType.Grant,
            Amount = 1,
            BalanceAfter = 1,
            Timestamp = Now.AddDays(-3),
            Description = "Welcome"
        });
        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    private Task<SharedKernel.Result<AdminUsersResponse>> List(AdminGetUsersQuery query) =>
        new AdminGetUsersQueryHandler(_context, _time).Handle(query);

    [Fact]
    public async Task Pages_newest_first_by_default()
    {
        var result = await List(new AdminGetUsersQuery { Page = 1, PageSize = 2 });

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(3);
        result.Value.PageSize.Should().Be(2);
        result.Value.Items.Select(u => u.Email).Should().Equal("boss@quizlas.se", "bertil@example.com");

        var second = await List(new AdminGetUsersQuery { Page = 2, PageSize = 2 });
        second.Value.Items.Select(u => u.Email).Should().Equal("anna@example.com");
    }

    [Theory]
    [InlineData("ANNA", "anna@example.com")]   // email/first name, case-insensitive
    [InlineData("annaquiz", "anna@example.com")] // username
    [InlineData("berg", "bertil@example.com")]  // last name
    [InlineData("quizlas.se", "boss@quizlas.se")]
    public async Task Search_matches_email_name_and_username(string search, string expectedEmail)
    {
        var result = await List(new AdminGetUsersQuery { Search = search });

        result.Value.Items.Should().ContainSingle().Which.Email.Should().Be(expectedEmail);
        result.Value.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task Filters_by_role_and_verification()
    {
        var admins = await List(new AdminGetUsersQuery { Role = UserRole.Admin });
        admins.Value.Items.Should().ContainSingle().Which.Id.Should().Be(_admin.Id);

        var unverified = await List(new AdminGetUsersQuery { Verified = false });
        unverified.Value.Items.Should().ContainSingle().Which.Id.Should().Be(_bertil.Id);
    }

    [Fact]
    public async Task Sorts_by_quiz_count_and_name()
    {
        var byQuizzes = await List(new AdminGetUsersQuery { Sort = "quizCount", Descending = true });
        byQuizzes.Value.Items.Select(u => u.QuizCount).Should().Equal(2, 1, 0);

        var byName = await List(new AdminGetUsersQuery { Sort = "displayName", Descending = false });
        byName.Value.Items.Select(u => u.DisplayName).Should().Equal("Anna Andersson", "Bertil Berg", "Cecilia Chef");
    }

    [Fact]
    public async Task Rejects_unknown_sort()
    {
        var result = await List(new AdminGetUsersQuery { Sort = "passwordHash" });

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Code.Should().Be("User.InvalidSort");
    }

    [Fact]
    public async Task Reports_credit_balance_and_sign_in_method()
    {
        var result = await List(new AdminGetUsersQuery());
        var items = result.Value.Items.ToDictionary(u => u.Id);

        items[_anna.Id].CreditBalance.Should().Be(1);
        items[_anna.Id].AuthProvider.Should().Be("email");
        items[_anna.Id].Username.Should().Be("annaquiz");
        items[_bertil.Id].AuthProvider.Should().Be("google");
        items[_bertil.Id].EmailVerified.Should().BeFalse();
        items[_admin.Id].AuthProvider.Should().Be("both");
    }

    [Fact]
    public async Task Detail_includes_quizzes_and_credit_history()
    {
        var result = await new AdminGetUserDetailQueryHandler(_context, _time).Handle(new AdminGetUserDetailQuery(_anna.Id));

        result.IsSuccess.Should().BeTrue();
        result.Value.Email.Should().Be("anna@example.com");
        result.Value.QuizCount.Should().Be(1);
        result.Value.Quizzes.Should().ContainSingle();
        result.Value.CreditTransactions.Should().ContainSingle().Which.Description.Should().Be("Welcome");
    }

    [Fact]
    public async Task Detail_fails_for_unknown_user()
    {
        var result = await new AdminGetUserDetailQueryHandler(_context, _time).Handle(new AdminGetUserDetailQuery(Guid.NewGuid()));

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Code.Should().Be("User.NotFound");
    }

    private static User NewUser(
        string email,
        string firstName,
        string lastName,
        DateTimeOffset created,
        bool verified = true,
        UserRole role = UserRole.User,
        string? username = null,
        string? googleSubject = null,
        string passwordHash = "hash") => new()
    {
        Email = email,
        PasswordHash = passwordHash,
        FirstName = firstName,
        LastName = lastName,
        CreatedOnUtc = created,
        EmailVerifiedOnUtc = verified ? created : null,
        Role = role,
        Username = username,
        GoogleSubject = googleSubject
    };

    private static Quiz NewQuiz(Guid ownerId) => new()
    {
        Title = "Quiz",
        Description = "Description",
        DecisiveQuestion = "Q",
        DecisiveAnswer = "A",
        OwnerId = ownerId
    };

    private static Credit NewCredit(Guid userId, bool used = false, bool expired = false) => new()
    {
        UserId = userId,
        Source = "test",
        IsUsed = used,
        ExpiresAt = expired ? Now.AddDays(-1) : Now.AddDays(30)
    };
}
