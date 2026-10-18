using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class ContactMessageConfiguration : IEntityTypeConfiguration<ContactMessage>
{
    public void Configure(EntityTypeBuilder<ContactMessage> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Email)
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(x => x.Message)
            .HasMaxLength(5000)
            .IsRequired();

        builder.Property(x => x.ClientIp)
            .HasMaxLength(45); // IPv6 max length

        builder.Property(x => x.Kind).HasConversion<int>();
        builder.Property(x => x.PagePath).HasMaxLength(ContactMessage.MaxPagePathLength);
        builder.Property(x => x.DeviceKind).HasMaxLength(16);

        builder.Property(x => x.IsRead)
            .HasDefaultValue(false);

        // Index for filtering unread messages
        builder.HasIndex(x => x.IsRead)
            .HasDatabaseName("IX_ContactMessages_IsRead");

        // Index for sorting by creation date
        builder.HasIndex(x => x.Created)
            .HasDatabaseName("IX_ContactMessages_Created");
    }
}