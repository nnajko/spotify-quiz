using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class BannerConfiguration : IEntityTypeConfiguration<Banner>
{
    public void Configure(EntityTypeBuilder<Banner> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Text)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.IsActive)
            .HasDefaultValue(false);

        builder.Property(x => x.LinkUrl)
            .HasMaxLength(500);

        builder.Property(x => x.LinkLabel)
            .HasMaxLength(100);

        // Filtered unique index: at most one row may have IsActive == true.
        builder.HasIndex(x => x.IsActive)
            .HasDatabaseName("IX_Banners_IsActive_Active")
            .HasFilter("\"IsActive\" = true")
            .IsUnique();
    }
}
