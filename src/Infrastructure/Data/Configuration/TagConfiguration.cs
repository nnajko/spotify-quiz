using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Slug).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(50).IsRequired();
        builder.Property(x => x.IsActive).HasDefaultValue(true);

        builder.Property(x => x.IsCollection).HasDefaultValue(false);
        builder.Property(x => x.CollectionTitleSv).HasMaxLength(100);
        builder.Property(x => x.CollectionTitleEn).HasMaxLength(100);
        builder.Property(x => x.CollectionIntroSv).HasMaxLength(2000);
        builder.Property(x => x.CollectionIntroEn).HasMaxLength(2000);
        builder.Property(x => x.CollectionSortOrder).HasDefaultValue(0);

        builder.HasIndex(x => x.Slug).IsUnique();

        builder.HasMany(x => x.Quizzes).WithMany(x => x.Tags);
    }
}
