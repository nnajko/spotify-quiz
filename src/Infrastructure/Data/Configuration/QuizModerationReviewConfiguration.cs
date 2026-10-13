using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class QuizModerationReviewConfiguration : IEntityTypeConfiguration<QuizModerationReview>
{
    public void Configure(EntityTypeBuilder<QuizModerationReview> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Mode).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.AiDecision).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.FinalDecision).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.AppliedAction).HasConversion<string>().HasMaxLength(20);

        builder.Property(x => x.DeterministicIssuesJson).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.WordListHitsJson).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.AiCategoriesJson).HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.AiOffendingFieldsJson).HasColumnType("jsonb").IsRequired();

        builder.Property(x => x.AiReasonForAdmin).HasMaxLength(2000);
        builder.Property(x => x.AiFeedbackForUser).HasMaxLength(1000);
        builder.Property(x => x.AiError).HasMaxLength(500);
        builder.Property(x => x.ModelName).HasMaxLength(100);

        builder.HasOne(x => x.Quiz)
            .WithMany()
            .HasForeignKey(x => x.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        // Latest review per quiz, and the shadow-results window.
        builder.HasIndex(x => new { x.QuizId, x.Created })
            .IsDescending(false, true)
            .HasDatabaseName("IX_QuizModerationReviews_QuizId_Created");

        builder.HasIndex(x => x.Created)
            .HasDatabaseName("IX_QuizModerationReviews_Created");
    }
}
