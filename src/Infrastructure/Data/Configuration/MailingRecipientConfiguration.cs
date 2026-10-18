using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class MailingRecipientConfiguration : IEntityTypeConfiguration<MailingRecipient>
{
    public void Configure(EntityTypeBuilder<MailingRecipient> builder)
    {
        builder.HasKey(x => x.Id);

        // One row per user and mailing: nobody is emailed or credited twice for the same mailing
        builder.HasIndex(x => new { x.MailingId, x.UserId }).IsUnique();

        // Batches pick pending recipients in order; the daily limit counts recent sends
        builder.HasIndex(x => new { x.MailingId, x.Status });
        builder.HasIndex(x => x.SentOnUtc);

        builder.Property(x => x.Email).HasMaxLength(320).IsRequired();
        builder.Property(x => x.Status).HasConversion<int>();
        builder.Property(x => x.Error).HasMaxLength(MailingRecipient.MaxErrorLength);

        // Deleting an account removes its recipient rows (the email snapshot is personal data)
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
