using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class MailingConfiguration : IEntityTypeConfiguration<Mailing>
{
    public void Configure(EntityTypeBuilder<Mailing> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(Mailing.MaxNameLength).IsRequired();
        builder.Property(x => x.Subject).HasMaxLength(Mailing.MaxSubjectLength).IsRequired();
        builder.Property(x => x.Preheader).HasMaxLength(Mailing.MaxPreheaderLength).IsRequired();
        builder.Property(x => x.Body).HasMaxLength(Mailing.MaxBodyLength).IsRequired();
        builder.Property(x => x.Audience).HasConversion<int>();
        builder.Property(x => x.Status).HasConversion<int>();

        // The send job looks for mailings that are currently sending
        builder.HasIndex(x => x.Status);

        builder.HasMany(x => x.Recipients)
            .WithOne(r => r.Mailing)
            .HasForeignKey(r => r.MailingId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
