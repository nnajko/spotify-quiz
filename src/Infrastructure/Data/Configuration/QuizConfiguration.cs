using Domain.Common;
using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class QuizConfiguration : IEntityTypeConfiguration<Quiz>
{
    public void Configure(EntityTypeBuilder<Quiz> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title).HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(400);

        builder.Property(x => x.DecisiveQuestion).HasMaxLength(200);
        builder.Property(x => x.DecisiveAnswer).HasMaxLength(100);

        // Publication status fields
        builder.Property(x => x.PublicationStatus)
            .HasDefaultValue(PublicationStatus.Draft)
            .HasConversion<int>();

        builder.Property(x => x.ModerationFeedback).HasMaxLength(1000);
        builder.Property(x => x.SourcePlaylistIds).HasMaxLength(Quiz.SourcePlaylistIdsMaxLength);
        builder.Property(x => x.Theme).HasMaxLength(SeasonCatalog.SlugMaxLength);
        builder.Property(x => x.GenerationGuidance).HasMaxLength(Quiz.GenerationGuidanceMaxLength);
        builder.Property(x => x.Topic).HasMaxLength(Quiz.TopicMaxLength);
        builder.Property(x => x.IsPartyOnly).HasDefaultValue(false);

        // Stored as text like Style. No HasDefaultValue (EF would skip inserting Music = 0);
        // existing rows get 'Music' from the migration.
        builder.Property(x => x.Kind)
            .HasConversion<string>()
            .HasMaxLength(20);

        builder.Property(x => x.RejectionReason).HasMaxLength(500);

        // Cover image fields (Unsplash)
        builder.Property(x => x.CoverImageUrl).HasMaxLength(500);
        builder.Property(x => x.CoverImageThumbUrl).HasMaxLength(500);
        builder.Property(x => x.CoverImageAuthor).HasMaxLength(100);
        builder.Property(x => x.CoverImageAuthorUrl).HasMaxLength(500);
        builder.Property(x => x.CoverImageSearchKeywords).HasMaxLength(300);

        builder.Property(x => x.RegenerationsUsed).HasDefaultValue(0);

        builder.Property(x => x.RatingCount).HasDefaultValue(0);
        // RatingAverage is nullable double; default null → "no ratings yet".

        // Ignore the computed IsPublic property (not stored in DB)
        builder.Ignore(x => x.IsPublic);

        // Owner relationship
        builder.HasOne(x => x.Owner)
            .WithMany()
            .HasForeignKey(x => x.OwnerId)
            .OnDelete(DeleteBehavior.SetNull);

        // Reviewer relationship
        builder.HasOne(x => x.ReviewedBy)
            .WithMany()
            .HasForeignKey(x => x.ReviewedById)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(x => x.Sections).WithMany(x => x.Quizzes);

        // Remix lineage
        builder.HasOne(x => x.OriginalQuiz)
            .WithMany()
            .HasForeignKey(x => x.OriginalQuizId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(x => x.OriginalQuizId)
            .HasDatabaseName("IX_Quizzes_OriginalQuizId");

        builder.Property(x => x.RemixCount).HasDefaultValue(0);

        // No HasDefaultValue: EF would then skip inserting the CLR default (Festive = 0).
        // Existing rows get 'Classic' from the AddQuizStyle migration instead.
        builder.Property(x => x.Style)
            .HasConversion<string>()
            .HasMaxLength(20);

        // Indexes for performance
        builder.HasIndex(x => x.PublicationStatus)
            .HasDatabaseName("IX_Quizzes_PublicationStatus");

        builder.HasIndex(x => x.OwnerId)
            .HasDatabaseName("IX_Quizzes_OwnerId");

        builder.HasIndex(x => x.Created)
            .IsDescending()
            .HasDatabaseName("IX_Quizzes_Created_Desc");

        // Composite index for common query pattern (public quizzes sorted by date)
        builder.HasIndex(x => new { x.PublicationStatus, x.Created })
            .IsDescending(false, true)
            .HasDatabaseName("IX_Quizzes_PublicationStatus_Created");
    }
}