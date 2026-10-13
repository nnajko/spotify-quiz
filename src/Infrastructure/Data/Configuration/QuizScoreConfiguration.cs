using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class QuizScoreConfiguration : IEntityTypeConfiguration<QuizScore>
{
    public void Configure(EntityTypeBuilder<QuizScore> builder)
    {
        builder.HasKey(x => x.Id);

        // One best score per (quiz, user); the submit handler upserts.
        builder.HasIndex(x => new { x.QuizId, x.UserId }).IsUnique();

        // Leaderboard ordering: highest points first, earliest achiever wins ties.
        builder.HasIndex(x => new { x.QuizId, x.Points, x.AchievedAt });

        builder.HasOne(x => x.Quiz)
            .WithMany()
            .HasForeignKey(x => x.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
