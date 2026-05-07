using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class QuizRatingConfiguration : IEntityTypeConfiguration<QuizRating>
{
    public void Configure(EntityTypeBuilder<QuizRating> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Stars).IsRequired();

        // One rating per (quiz, user). Upserts in the command layer rely on this.
        builder.HasIndex(x => new { x.QuizId, x.UserId }).IsUnique();

        builder.HasOne(x => x.Quiz)
            .WithMany(q => q.Ratings)
            .HasForeignKey(x => x.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
