using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.FirstName).HasMaxLength(50);
        builder.Property(x => x.LastName).HasMaxLength(50);
        builder.Property(x => x.Email).HasMaxLength(75);
        builder.Property(x => x.PasswordHash).IsRequired();

        builder.Property(x => x.Role)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(UserRole.User);

        builder.Property(x => x.LanguagePreference)
            .HasMaxLength(10)
            .HasDefaultValue("sv")
            .IsRequired();

        builder.HasIndex(x => x.Email).IsUnique();

        builder.Property(x => x.Username).HasMaxLength(30);
        // Partial unique index: only enforce uniqueness when Username is not null,
        // so multiple users without a chosen handle don't collide.
        builder.HasIndex(x => x.Username)
            .IsUnique()
            .HasFilter("\"Username\" IS NOT NULL");
    }
}