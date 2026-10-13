using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class ProcessedStripeEventConfiguration : IEntityTypeConfiguration<ProcessedStripeEvent>
{
    public void Configure(EntityTypeBuilder<ProcessedStripeEvent> builder)
    {
        builder.HasKey(x => x.CheckoutSessionId);

        builder.Property(x => x.CheckoutSessionId).HasMaxLength(255);
        builder.Property(x => x.EventId).HasMaxLength(255).IsRequired();
        builder.Property(x => x.ProcessedAt).IsRequired();
        builder.Property(x => x.PackageId).HasMaxLength(50);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.TermsVersion).HasMaxLength(32);
    }
}
