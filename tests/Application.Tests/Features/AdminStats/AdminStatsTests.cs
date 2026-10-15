using Application.Common.Interfaces;
using Application.Features.AdminStats.Queries;
using Application.Tests.Features.DailyChallenges;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using NSubstitute;

using Xunit;

namespace Application.Tests.Features.AdminStats;

public sealed class AdminStatsTests : IDisposable
{
    // 11:00 in Stockholm (CET, +1), so "today" is 2026-11-20.
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly TestTimeProvider _time = new(Now);

    public void Dispose() => _context.Dispose();

    private static DateTimeOffset Utc(int month, int day, int hour = 12, int minute = 0) =>
        new(2026, month, day, hour, minute, 0, TimeSpan.Zero);

    private static User NewUser(DateTimeOffset created, bool verified = true) => new()
    {
        Email = $"{Guid.NewGuid():N}@example.com",
        PasswordHash = "hash",
        FirstName = "Test",
        LastName = "User",
        CreatedOnUtc = created,
        EmailVerifiedOnUtc = verified ? created : null
    };

    private static Quiz NewQuiz(DateTimeOffset created, PublicationStatus status = PublicationStatus.Draft) => new()
    {
        Title = "Quiz",
        Description = "Description",
        DecisiveQuestion = "Q",
        DecisiveAnswer = "A",
        PublicationStatus = status,
        Created = created
    };

    private Task<SharedKernel.Result<AdminStatsDto>> Stats(int days) =>
        new GetAdminStatsQueryHandler(_context, _time, Substitute.For<ICacheService>()).Handle(new GetAdminStatsQuery { Days = days });

    [Fact]
    public async Task Rejects_unsupported_period()
    {
        var result = await Stats(14);

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Code.Should().Be("AdminStats.InvalidDays");
    }

    [Fact]
    public async Task Series_is_zero_filled_oldest_first_and_ends_today()
    {
        var result = await Stats(7);

        result.IsSuccess.Should().BeTrue();
        var series = result.Value.Series;
        series.Should().HaveCount(7);
        series[0].Date.Should().Be(new DateOnly(2026, 11, 14));
        series[^1].Date.Should().Be(new DateOnly(2026, 11, 20));
        series.Should().OnlyContain(p => p.Signups == 0 && p.Plays == 0 && p.RevenueSek == 0);
        result.Value.Period.Days.Should().Be(7);
    }

    [Fact]
    public async Task Buckets_by_swedish_date_and_compares_with_the_previous_period()
    {
        _context.Users.AddRange(
            NewUser(Utc(11, 20, 9)),          // today
            NewUser(Utc(11, 14, 0, 30)),      // first day of the period
            NewUser(Utc(11, 13, 23, 30)),     // 00:30 on the 14th in Stockholm -> still in the period
            NewUser(Utc(11, 10), verified: false), // previous period
            NewUser(Utc(11, 1)));             // outside both
        _context.Quizzes.AddRange(
            NewQuiz(Utc(11, 18), PublicationStatus.Approved),
            NewQuiz(Utc(11, 9), PublicationStatus.PendingApproval));
        var quizId = Guid.NewGuid();
        _context.QuizPlaySessions.AddRange(
            new QuizPlaySession { QuizId = quizId, Mode = QuizPlayMode.Solo, StartedAt = Utc(11, 20, 8) },
            new QuizPlaySession { QuizId = quizId, Mode = QuizPlayMode.Hosted, StartedAt = Utc(11, 16) },
            new QuizPlaySession { QuizId = quizId, Mode = QuizPlayMode.Solo, StartedAt = Utc(11, 9) });
        _context.DailyChallengeResults.AddRange(
            new DailyChallengeResult { DailyChallengeId = Guid.NewGuid(), ChallengeDate = new DateOnly(2026, 11, 20), PlayerKey = "a" },
            new DailyChallengeResult { DailyChallengeId = Guid.NewGuid(), ChallengeDate = new DateOnly(2026, 11, 20), PlayerKey = "b" },
            new DailyChallengeResult { DailyChallengeId = Guid.NewGuid(), ChallengeDate = new DateOnly(2026, 11, 19), PlayerKey = "c" });
        _context.ProcessedStripeEvents.AddRange(
            Purchase(Utc(11, 15), 5900, "sek", credits: 5),
            Purchase(Utc(11, 15), 1000, "eur", credits: 1), // other currencies aren't counted as SEK revenue
            Purchase(Utc(11, 8), 1900, "sek", credits: 1));
        await _context.SaveChangesAsync();

        var result = await Stats(7);

        result.IsSuccess.Should().BeTrue();
        var stats = result.Value;
        stats.Period.Signups.Should().Be(3);
        stats.Period.QuizzesCreated.Should().Be(1);
        stats.Period.Plays.Should().Be(2);
        stats.Period.RevenueSek.Should().Be(59m);
        stats.Period.Previous.Signups.Should().Be(1);
        stats.Period.Previous.QuizzesCreated.Should().Be(1);
        stats.Period.Previous.Plays.Should().Be(1);
        stats.Period.Previous.RevenueSek.Should().Be(19m);

        stats.Series.Single(p => p.Date == new DateOnly(2026, 11, 14)).Signups.Should().Be(2);
        stats.Series[^1].Signups.Should().Be(1);
        stats.Series[^1].DailyPlayers.Should().Be(2);
        stats.Series.Single(p => p.Date == new DateOnly(2026, 11, 15)).RevenueSek.Should().Be(59m);

        stats.Totals.Users.Should().Be(5);
        stats.Totals.VerifiedUsers.Should().Be(4);
        stats.Totals.Quizzes.Should().Be(2);
        stats.Totals.PublishedQuizzes.Should().Be(1);
        stats.Totals.PendingReview.Should().Be(1);
        stats.Totals.Plays.Should().Be(3);
        stats.Totals.DailyPlayersToday.Should().Be(2);
        stats.Totals.CreditsPurchased.Should().Be(7);

        stats.RecentUsers.Should().HaveCount(5);
        stats.RecentUsers[0].CreatedOnUtc.Should().Be(Utc(11, 20, 9));
        stats.RecentQuizzes.Should().HaveCount(2);
        stats.RecentQuizzes[0].PublicationStatus.Should().Be(PublicationStatus.Approved);
    }

    [Fact]
    public async Task Badges_count_pending_work()
    {
        var flagged = NewQuiz(Utc(11, 1), PublicationStatus.PendingApproval);
        var approvedByAi = NewQuiz(Utc(11, 2), PublicationStatus.PendingApproval);
        var notReviewed = NewQuiz(Utc(11, 3), PublicationStatus.PendingApproval);
        var published = NewQuiz(Utc(11, 4), PublicationStatus.Approved);
        _context.Quizzes.AddRange(flagged, approvedByAi, notReviewed, published);
        _context.QuizModerationReviews.AddRange(
            Review(flagged.Id, Utc(11, 5), ModerationDecision.Approve),
            Review(flagged.Id, Utc(11, 6), ModerationDecision.RequestChanges), // latest wins
            Review(approvedByAi.Id, Utc(11, 5), ModerationDecision.NeedsHuman),
            Review(approvedByAi.Id, Utc(11, 6), ModerationDecision.Approve),
            Review(published.Id, Utc(11, 6), ModerationDecision.NeedsHuman)); // not pending -> ignored
        _context.QuizReports.AddRange(
            new QuizReport { QuizId = published.Id, Reason = QuizReportReason.WrongAnswer },
            new QuizReport { QuizId = published.Id, Reason = QuizReportReason.WrongAnswer, Status = QuizReportStatus.Resolved });
        _context.ContactMessages.AddRange(
            new ContactMessage { Email = "a@example.com", Message = "Hi" },
            new ContactMessage { Email = "b@example.com", Message = "Hi", IsRead = true });
        await _context.SaveChangesAsync();

        var result = await new GetAdminBadgesQueryHandler(_context).Handle(new GetAdminBadgesQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(new AdminBadgesDto
        {
            PendingReview = 3,
            OpenReports = 1,
            UnreadMessages = 1,
            ModerationFlagged = 1
        });
    }

    private static ProcessedStripeEvent Purchase(DateTimeOffset at, long amount, string currency, int credits) => new()
    {
        CheckoutSessionId = Guid.NewGuid().ToString(),
        EventId = Guid.NewGuid().ToString(),
        UserId = Guid.NewGuid(),
        CreditsGranted = credits,
        ProcessedAt = at,
        AmountTotal = amount,
        Currency = currency
    };

    private static QuizModerationReview Review(Guid quizId, DateTimeOffset created, ModerationDecision decision) => new()
    {
        QuizId = quizId,
        Created = created,
        ContentHash = "hash",
        DeterministicIssuesJson = "[]",
        WordListHitsJson = "[]",
        AiCategoriesJson = "[]",
        AiOffendingFieldsJson = "[]",
        FinalDecision = decision
    };
}
