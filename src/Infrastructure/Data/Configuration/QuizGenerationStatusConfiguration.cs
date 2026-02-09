using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class QuizGenerationStatusConfiguration : IEntityTypeConfiguration<QuizGenerationStatus>
{
    public void Configure(EntityTypeBuilder<QuizGenerationStatus> builder)
    {
        builder.HasKey(x => x.QuizId);

        builder.Property(x => x.OwnerId).IsRequired();
        builder.Property(x => x.Phase)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(GenerationPhase.Queued);
        builder.Property(x => x.StartedAt).IsRequired();
        builder.Property(x => x.ErrorMessage).HasMaxLength(500);

        builder.HasIndex(x => x.OwnerId);
        builder.HasIndex(x => x.Phase);
    }
}
