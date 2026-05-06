using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TokenHash).HasMaxLength(128);

        builder.HasIndex(x => x.TokenHash);

        builder.HasIndex(x => x.UserId);

        builder.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
    }
}