using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

internal sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options), IApplicationDbContext
{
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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}