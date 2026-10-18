using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class SongPlaybackFailureConfiguration : IEntityTypeConfiguration<SongPlaybackFailure>
{
    public void Configure(EntityTypeBuilder<SongPlaybackFailure> builder)
    {
        builder.HasKey(x => x.Id);

        // One counter per song, day, error type and source
        builder.HasIndex(x => new { x.SongId, x.Day, x.ErrorType, x.Source }).IsUnique();

        // The admin list filters on recent days; retention deletes old ones
        builder.HasIndex(x => x.Day);
        builder.HasIndex(x => x.LastFailedAt);

        builder.Property(x => x.ErrorType).HasMaxLength(SongPlaybackFailure.MaxErrorTypeLength).IsRequired();
        builder.Property(x => x.Source).HasMaxLength(SongPlaybackFailure.MaxSourceLength).IsRequired();
        builder.Property(x => x.PreviewHost).HasMaxLength(SongPlaybackFailure.MaxPreviewHostLength);

        builder.HasOne(x => x.Song)
            .WithMany()
            .HasForeignKey(x => x.SongId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
