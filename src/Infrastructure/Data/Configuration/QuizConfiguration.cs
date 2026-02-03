using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class QuizConfiguration : IEntityTypeConfiguration<Quiz>
{
    public void Configure(EntityTypeBuilder<Quiz> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title).HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(400);

        builder.Property(x => x.DecisiveQuestion).HasMaxLength(200);
        builder.Property(x => x.DecisiveAnswer).HasMaxLength(100);

        builder.HasMany(x => x.Sections).WithMany(x => x.Quizzes);
    }
}
