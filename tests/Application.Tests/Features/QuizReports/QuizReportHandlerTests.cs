using Application.Common.Interfaces;
using Application.Features.QuizReports.Commands;
using Application.Features.QuizReports.Queries;
using Application.Tests.Features.DailyChallenges;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.QuizReports;

public sealed class QuizReportHandlerTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly TestTimeProvider _time = new(new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly IRateLimitService _rateLimit = Substitute.For<IRateLimitService>();
    private readonly Guid _ownerId = Guid.NewGuid();
    private readonly Quiz _approved;
    private readonly Quiz _draft;
    private readonly Question _question;

    public QuizReportHandlerTests()
    {
        _rateLimit.TryAcquire(default!, default!, default, default).ReturnsForAnyArgs(true);

        _question = new Question { SongId = Guid.NewGuid(), SongQuestion = "Year?", SongAnswer = "1965" };
        _approved = NewQuiz(PublicationStatus.Approved, new Section { Title = "S", Description = "D", Questions = [_question] });
        _draft = NewQuiz(PublicationStatus.Draft, new Section { Title = "S2", Description = "D2" });
        _context.Quizzes.AddRange(_approved, _draft);
        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    private Quiz NewQuiz(PublicationStatus status, params Section[] sections) => new()
    {
        Title = "Quiz",
        Description = "Description",
        DecisiveQuestion = "Q",
        DecisiveAnswer = "A",
        OwnerId = _ownerId,
        PublicationStatus = status,
        Sections = [.. sections]
    };

    private static ICurrentUser User(Guid? id, bool admin = false)
    {
        var user = Substitute.For<ICurrentUser>();
        user.UserId.Returns(id);
        user.IsAdmin.Returns(admin);
        return user;
    }

    private CreateQuizReportCommandHandler CreateHandler(ICurrentUser user) =>
        new(_context, user, _rateLimit, _time, NullLogger<CreateQuizReportCommandHandler>.Instance);

    private static CreateQuizReportCommand Report(Quiz quiz, Guid? questionId = null, QuizReportReason reason = QuizReportReason.FactuallyWrong, string? comment = null) => new()
    {
        QuizId = quiz.Id,
        QuestionId = questionId,
        Reason = reason,
        Comment = comment,
        ClientIp = "203.0.113.5"
    };

    [Fact]
    public async Task Create_AnonymousReportOnApprovedQuiz_IsStoredWithoutIdentity()
    {
        var result = await CreateHandler(User(null)).Handle(Report(_approved, _question.Id, comment: "  Fel år  "));

        result.IsSuccess.Should().BeTrue();
        var report = _context.QuizReports.Single();
        report.QuestionId.Should().Be(_question.Id);
        report.ReporterUserId.Should().BeNull();
        report.Comment.Should().Be("Fel år");
        report.Status.Should().Be(QuizReportStatus.Open);
        report.CreatedAt.Should().Be(_time.GetUtcNow());
    }

    [Fact]
    public async Task Create_QuestionOutsideQuiz_IsRejected()
    {
        var result = await CreateHandler(User(null)).Handle(Report(_approved, Guid.NewGuid()));

        result.ApplicationError.Should().Be(QuizReportErrors.UnknownQuestion);
        _context.QuizReports.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_DraftQuizByStranger_LooksNotFound()
    {
        var result = await CreateHandler(User(Guid.NewGuid())).Handle(Report(_draft));

        result.ApplicationError.Should().Be(QuizErrors.NotFound);
    }

    [Fact]
    public async Task Create_DraftQuizByOwner_IsAllowed()
    {
        var result = await CreateHandler(User(_ownerId)).Handle(Report(_draft));

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Create_SameUserSameQuestionAndReasonWhileOpen_CountsOnce()
    {
        var handler = CreateHandler(User(Guid.NewGuid()));

        await handler.Handle(Report(_approved, _question.Id));
        await handler.Handle(Report(_approved, _question.Id));
        await handler.Handle(Report(_approved, _question.Id, QuizReportReason.WrongAnswer));

        _context.QuizReports.Count().Should().Be(2);
    }

    [Fact]
    public async Task Create_RateLimited_IsRejected()
    {
        _rateLimit.TryAcquire(default!, default!, default, default).ReturnsForAnyArgs(false);

        var result = await CreateHandler(User(null)).Handle(Report(_approved));

        result.ApplicationError.Should().Be(QuizReportErrors.RateLimited);
        _context.QuizReports.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_TooLongComment_IsRejected()
    {
        var result = await CreateHandler(User(null)).Handle(Report(_approved, comment: new string('x', QuizReport.MaxCommentLength + 1)));

        result.ApplicationError.Should().Be(QuizReportErrors.CommentTooLong);
    }

    [Fact]
    public async Task GetQuizReports_OwnerSeesCountsPerQuestionAndReason()
    {
        var anonymous = CreateHandler(User(null));
        await anonymous.Handle(Report(_approved, _question.Id, comment: "Det var 1966"));
        await anonymous.Handle(Report(_approved, _question.Id, QuizReportReason.WrongAnswer));
        await anonymous.Handle(Report(_approved, reason: QuizReportReason.Inappropriate));

        var result = await new GetQuizReportsQueryHandler(_context, User(_ownerId)).Handle(new GetQuizReportsQuery { QuizId = _approved.Id });

        result.IsSuccess.Should().BeTrue();
        result.Value.OpenCount.Should().Be(3);
        var questionGroup = result.Value.Groups.Single(g => g.QuestionId == _question.Id);
        questionGroup.Count.Should().Be(2);
        questionGroup.Reasons.Should().Contain("FactuallyWrong", 1).And.Contain("WrongAnswer", 1);
        questionGroup.Comments.Should().ContainSingle(c => c.Comment == "Det var 1966");
        result.Value.Groups.Should().Contain(g => g.QuestionId == null && g.Count == 1);
    }

    [Fact]
    public async Task GetQuizReports_StrangerGetsNotFound()
    {
        var result = await new GetQuizReportsQueryHandler(_context, User(Guid.NewGuid())).Handle(new GetQuizReportsQuery { QuizId = _approved.Id });

        result.ApplicationError.Should().Be(QuizErrors.NotFound);
    }

    [Fact]
    public async Task ResolveQuizReports_OwnerClosesOnlyThatQuestionsOpenReports()
    {
        var anonymous = CreateHandler(User(null));
        await anonymous.Handle(Report(_approved, _question.Id));
        await anonymous.Handle(Report(_approved, reason: QuizReportReason.Inappropriate));

        var result = await new ResolveQuizReportsCommandHandler(_context, User(_ownerId), _time)
            .Handle(new ResolveQuizReportsCommand { QuizId = _approved.Id, QuestionId = _question.Id });

        result.Value.Resolved.Should().Be(1);
        var resolved = _context.QuizReports.Single(r => r.QuestionId == _question.Id);
        resolved.Status.Should().Be(QuizReportStatus.Resolved);
        resolved.ResolvedById.Should().Be(_ownerId);
        resolved.ResolvedAt.Should().Be(_time.GetUtcNow());
        _context.QuizReports.Single(r => r.QuestionId == null).Status.Should().Be(QuizReportStatus.Open);
    }

    [Fact]
    public async Task CloseReport_AdminDismisses_StrangerCannot()
    {
        await CreateHandler(User(null)).Handle(Report(_approved, _question.Id));
        var reportId = _context.QuizReports.Single().Id;

        var stranger = await new CloseQuizReportCommandHandler(_context, User(Guid.NewGuid()), _time)
            .Handle(new CloseQuizReportCommand { ReportId = reportId, Status = QuizReportStatus.Dismissed });
        stranger.ApplicationError.Should().Be(QuizReportErrors.NotFound);

        var adminId = Guid.NewGuid();
        var admin = await new CloseQuizReportCommandHandler(_context, User(adminId, admin: true), _time)
            .Handle(new CloseQuizReportCommand { ReportId = reportId, Status = QuizReportStatus.Dismissed });
        admin.IsSuccess.Should().BeTrue();
        _context.QuizReports.Single().Status.Should().Be(QuizReportStatus.Dismissed);

        var again = await new CloseQuizReportCommandHandler(_context, User(adminId, admin: true), _time)
            .Handle(new CloseQuizReportCommand { ReportId = reportId, Status = QuizReportStatus.Resolved });
        again.ApplicationError.Should().Be(QuizReportErrors.AlreadyClosed);
    }

    [Fact]
    public async Task AdminList_FiltersByStatusAndReason()
    {
        var anonymous = CreateHandler(User(null));
        await anonymous.Handle(Report(_approved, _question.Id));
        await anonymous.Handle(Report(_approved, reason: QuizReportReason.Inappropriate));

        var result = await new GetAdminQuizReportsQueryHandler(_context)
            .Handle(new GetAdminQuizReportsQuery { Status = QuizReportStatus.Open, Reason = QuizReportReason.Inappropriate });

        result.Value.TotalCount.Should().Be(1);
        result.Value.Items.Single().QuizTitle.Should().Be("Quiz");
        result.Value.Items.Single().ReportedByLoggedInUser.Should().BeFalse();
    }
}
