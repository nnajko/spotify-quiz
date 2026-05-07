using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class QuizFavoriteConfiguration : IEntityTypeConfiguration<QuizFavorite>
{
    public void Configure(EntityTypeBuilder<QuizFavorite> builder)
    {
        builder.HasKey(x => x.Id);

        // One favorite per (quiz, user). Insert handlers rely on this.
        builder.HasIndex(x => new { x.QuizId, x.UserId }).IsUnique();
        // Common access pattern: list a user's favorites ordered by Created.
        builder.HasIndex(x => new { x.UserId, x.Created });

        builder.HasOne(x => x.Quiz)
            .WithMany(q => q.Favorites)
            .HasForeignKey(x => x.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
