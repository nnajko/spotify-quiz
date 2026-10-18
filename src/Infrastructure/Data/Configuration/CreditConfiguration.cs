using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class CreditConfiguration : IEntityTypeConfiguration<Credit>
{
    public void Configure(EntityTypeBuilder<Credit> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Source)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.ExternalReference)
            .HasMaxLength(255);

        builder.Property(x => x.IsUsed)
            .HasDefaultValue(false);

        // Relationship to User
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Index for finding valid credits efficiently
        builder.HasIndex(x => new { x.UserId, x.IsUsed, x.ExpiresAt })
            .HasDatabaseName("IX_Credits_UserId_IsUsed_ExpiresAt");

        // Index for expiration cleanup job
        builder.HasIndex(x => x.ExpiresAt)
            .HasDatabaseName("IX_Credits_ExpiresAt");

        // Database backstop: at most one re-engagement bonus credit per user
        builder.HasIndex(x => new { x.UserId, x.Source })
            .IsUnique()
            .HasFilter("\"Source\" = 'reengagement_bonus'")
            .HasDatabaseName("IX_Credits_UserId_Source_ReengagementBonus");

        // Database backstop: at most one bonus credit per user and mailing ("mailing:{id}")
        builder.HasIndex(x => new { x.UserId, x.ExternalReference })
            .IsUnique()
            .HasFilter("\"Source\" = 'mailing_bonus'")
            .HasDatabaseName("IX_Credits_UserId_ExternalReference_MailingBonus");
    }
}