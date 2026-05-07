using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class QuizPlaySessionConfiguration : IEntityTypeConfiguration<QuizPlaySession>
{
    public void Configure(EntityTypeBuilder<QuizPlaySession> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Mode).HasConversion<int>();
        builder.Property(x => x.StartedAt).IsRequired();

        // Aggregation hot-path: analytics groups by QuizId and StartedAt date.
        builder.HasIndex(x => new { x.QuizId, x.StartedAt })
            .HasDatabaseName("IX_QuizPlaySessions_QuizId_StartedAt");

        builder.HasOne(x => x.Quiz)
            .WithMany()
            .HasForeignKey(x => x.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
