using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.SongQuestion).HasMaxLength(500).IsRequired();
        builder.Property(x => x.SongAnswer).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Order).HasDefaultValue(0);

        builder.HasMany(x => x.Sections).WithMany(x => x.Questions);
    }
}