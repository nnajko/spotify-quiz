using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class ModerationTermConfiguration : IEntityTypeConfiguration<ModerationTerm>
{
    public void Configure(EntityTypeBuilder<ModerationTerm> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Term).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.Note).HasMaxLength(200);

        builder.HasIndex(x => new { x.Kind, x.Term })
            .IsUnique()
            .HasDatabaseName("IX_ModerationTerms_Kind_Term");
    }
}
