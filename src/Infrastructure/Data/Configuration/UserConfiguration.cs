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

        // now() default for rows that existed before the column; the migration backfills them.
        builder.Property(x => x.CreatedOnUtc).HasDefaultValueSql("now()");

        // Existing accounts get the email too (on by default, like new ones). The sentinel is
        // true so EF still writes an explicit false instead of falling back to the default.
        builder.Property(x => x.QuizReadyEmails).HasDefaultValue(true).HasSentinel(true);
        builder.Property(x => x.NewsEmails).HasDefaultValue(true).HasSentinel(true);

        builder.Property(x => x.GoogleSubject).HasMaxLength(255);
        builder.HasIndex(x => x.GoogleSubject)
            .IsUnique()
            .HasFilter("\"GoogleSubject\" IS NOT NULL");
    }
}