using Domain.Common;
using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class SeasonQuizConfiguration : IEntityTypeConfiguration<SeasonQuiz>
{
    public void Configure(EntityTypeBuilder<SeasonQuiz> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.SeasonSlug).HasMaxLength(SeasonCatalog.SlugMaxLength).IsRequired();

        // A quiz appears at most once per season; pages read a season's list in order.
        builder.HasIndex(x => new { x.SeasonSlug, x.QuizId }).IsUnique();
        builder.HasIndex(x => new { x.SeasonSlug, x.SortOrder });

        builder.HasOne(x => x.Quiz)
            .WithMany()
            .HasForeignKey(x => x.QuizId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
