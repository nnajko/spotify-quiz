using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class ReengagementRecipientConfiguration : IEntityTypeConfiguration<ReengagementRecipient>
{
    public void Configure(EntityTypeBuilder<ReengagementRecipient> builder)
    {
        builder.HasKey(x => x.Id);

        // One row per user: the guarantee that nobody is emailed or credited twice
        builder.HasIndex(x => x.UserId)
            .IsUnique()
            .HasDatabaseName("IX_ReengagementRecipients_UserId");

        builder.HasIndex(x => new { x.Status, x.QueuedOnUtc })
            .HasDatabaseName("IX_ReengagementRecipients_Status_QueuedOnUtc");

        builder.Property(x => x.Status)
            .HasConversion<int>();

        builder.Property(x => x.LastError)
            .HasMaxLength(500);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
