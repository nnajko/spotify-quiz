using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class CreditTransactionConfiguration : IEntityTypeConfiguration<CreditTransaction>
{
    public void Configure(EntityTypeBuilder<CreditTransaction> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Type)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.Description)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(x => x.ExternalReference)
            .HasMaxLength(255);

        // Relationship to User
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Relationship to Credit (optional)
        builder.HasOne(x => x.Credit)
            .WithMany()
            .HasForeignKey(x => x.CreditId)
            .OnDelete(DeleteBehavior.SetNull);

        // Index for user transaction history
        builder.HasIndex(x => new { x.UserId, x.Timestamp })
            .HasDatabaseName("IX_CreditTransactions_UserId_Timestamp")
            .IsDescending(false, true);

        // Index for audit queries by type
        builder.HasIndex(x => x.Type)
            .HasDatabaseName("IX_CreditTransactions_Type");
    }
}
