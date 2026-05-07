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
    public DbSet<Tag> Tags { get; }
    public DbSet<QuizRating> QuizRatings { get; }
    public DbSet<QuizFavorite> QuizFavorites { get; }
    public DbSet<QuizPlaySession> QuizPlaySessions { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}