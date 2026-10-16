using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class QuizReportConfiguration : IEntityTypeConfiguration<QuizReport>
{
    public void Configure(EntityTypeBuilder<QuizReport> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Reason).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Comment).HasMaxLength(QuizReport.MaxCommentLength);

        builder.HasOne(x => x.Quiz)
            .WithMany()
            .HasForeignKey(x => x.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Question)
            .WithMany()
            .HasForeignKey(x => x.QuestionId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.TriviaQuestion)
            .WithMany()
            .HasForeignKey(x => x.TriviaQuestionId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.ReporterUser)
            .WithMany()
            .HasForeignKey(x => x.ReporterUserId)
            .OnDelete(DeleteBehavior.SetNull);

        // Owner/editor view: open reports per quiz; admin list: newest first by status.
        builder.HasIndex(x => new { x.QuizId, x.Status });
        builder.HasIndex(x => new { x.Status, x.CreatedAt });
        builder.HasIndex(x => x.QuestionId);
        builder.HasIndex(x => x.TriviaQuestionId);
        builder.HasIndex(x => x.ReporterUserId);
    }
}
