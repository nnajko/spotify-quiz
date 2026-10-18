using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace Common.Tests.Fixtures;

/// <summary>
/// In-memory database context for unit testing.
/// Creates a fresh database instance for each test.
/// </summary>
public sealed class MockDbContext : DbContext, IApplicationDbContext
{
    public MockDbContext(DbContextOptions<MockDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<QuizGenerationStatus>(builder =>
        {
            builder.HasKey(x => x.QuizId);
            builder.Property(x => x.Phase).HasConversion<string>();
        });

        modelBuilder.Entity<ProcessedStripeEvent>().HasKey(x => x.CheckoutSessionId);
    }

    public DbSet<Song> Songs => Set<Song>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Section> Sections => Set<Section>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<Credit> Credits => Set<Credit>();
    public DbSet<CreditTransaction> CreditTransactions => Set<CreditTransaction>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<QuizGenerationStatus> QuizGenerationStatuses => Set<QuizGenerationStatus>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<EmailVerificationToken> EmailVerificationTokens => Set<EmailVerificationToken>();
    public DbSet<Banner> Banners => Set<Banner>();
    public DbSet<QuizRating> QuizRatings => Set<QuizRating>();
    public DbSet<QuizFavorite> QuizFavorites => Set<QuizFavorite>();
    public DbSet<SeasonQuiz> SeasonQuizzes => Set<SeasonQuiz>();
    public DbSet<TriviaQuestion> TriviaQuestions => Set<TriviaQuestion>();
    public DbSet<QuizPlaySession> QuizPlaySessions => Set<QuizPlaySession>();
    public DbSet<DailyChallenge> DailyChallenges => Set<DailyChallenge>();
    public DbSet<DailyChallengeSong> DailyChallengeSongs => Set<DailyChallengeSong>();
    public DbSet<DailyChallengeResult> DailyChallengeResults => Set<DailyChallengeResult>();
    public DbSet<QuizScore> QuizScores => Set<QuizScore>();
    public DbSet<ReengagementRecipient> ReengagementRecipients => Set<ReengagementRecipient>();
    public DbSet<QuizModerationReview> QuizModerationReviews => Set<QuizModerationReview>();
    public DbSet<QuizReport> QuizReports => Set<QuizReport>();
    public DbSet<ModerationTerm> ModerationTerms => Set<ModerationTerm>();
    public DbSet<ProcessedStripeEvent> ProcessedStripeEvents => Set<ProcessedStripeEvent>();
    public DbSet<Mailing> Mailings => Set<Mailing>();
    public DbSet<MailingRecipient> MailingRecipients => Set<MailingRecipient>();
    public DbSet<SongPlaybackFailure> SongPlaybackFailures => Set<SongPlaybackFailure>();

    /// <summary>
    /// Creates a new in-memory database context with a unique database name.
    /// Each call creates a fresh, isolated database instance.
    /// </summary>
    public static MockDbContext Create()
    {
        var options = new DbContextOptionsBuilder<MockDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var context = new MockDbContext(options);
        context.Database.EnsureCreated();

        return context;
    }

    /// <summary>
    /// Creates a new in-memory database context with pre-seeded data.
    /// </summary>
    /// <param name="seedAction">Action to seed the database with test data.</param>
    public static MockDbContext CreateWithData(Action<MockDbContext> seedAction)
    {
        var context = Create();
        seedAction(context);
        context.SaveChanges();

        return context;
    }
}