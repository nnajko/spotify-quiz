using Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Application.Common.Interfaces;

public interface IApplicationDbContext
{
    public DbSet<Song> Songs { get; }
    public DbSet<User> Users { get; }
    public DbSet<RefreshToken> RefreshTokens { get; }
    public DbSet<Section> Sections { get; }
    public DbSet<Question> Questions { get; }
    public DbSet<Quiz> Quizzes { get; }
    public DbSet<Credit> Credits { get; }
    public DbSet<CreditTransaction> CreditTransactions { get; }
    public DbSet<ContactMessage> ContactMessages { get; }
    public DbSet<QuizGenerationStatus> QuizGenerationStatuses { get; }
    public DbSet<PasswordResetToken> PasswordResetTokens { get; }
    public DbSet<EmailVerificationToken> EmailVerificationTokens { get; }
    public DbSet<Banner> Banners { get; }
    public DbSet<QuizRating> QuizRatings { get; }
    public DbSet<QuizFavorite> QuizFavorites { get; }

    public DbSet<SeasonQuiz> SeasonQuizzes { get; }
    public DbSet<TriviaQuestion> TriviaQuestions { get; }
    public DbSet<QuizPlaySession> QuizPlaySessions { get; }
    public DbSet<DailyChallenge> DailyChallenges { get; }
    public DbSet<DailyChallengeSong> DailyChallengeSongs { get; }
    public DbSet<DailyChallengeResult> DailyChallengeResults { get; }
    public DbSet<QuizScore> QuizScores { get; }
    public DbSet<ReengagementRecipient> ReengagementRecipients { get; }
    public DbSet<QuizModerationReview> QuizModerationReviews { get; }
    public DbSet<ModerationTerm> ModerationTerms { get; }
    public DbSet<QuizReport> QuizReports { get; }
    public DbSet<ProcessedStripeEvent> ProcessedStripeEvents { get; }
    public DbSet<Mailing> Mailings { get; }
    public DbSet<MailingRecipient> MailingRecipients { get; }
    public DbSet<SongPlaybackFailure> SongPlaybackFailures { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}