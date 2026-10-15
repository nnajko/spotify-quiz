using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class SongConfiguration : IEntityTypeConfiguration<Song>
{
    public void Configure(EntityTypeBuilder<Song> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Identifier).HasMaxLength(36).IsRequired();
        builder.Property(x => x.Artist).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Year).IsRequired();
        builder.Property(x => x.IsOriginalReleaseVerified).HasDefaultValue(false);
        builder.Property(x => x.IsYearReliable).HasDefaultValue(false);
        builder.Property(x => x.Isrc).HasMaxLength(15);
        builder.Property(x => x.PreviewUrl).HasMaxLength(500);

        builder.HasIndex(x => x.Identifier).IsUnique();
        // The year re-check tool scans for songs that haven't been checked with the current rules.
        builder.HasIndex(x => x.YearCheckedOnUtc);
    }
}