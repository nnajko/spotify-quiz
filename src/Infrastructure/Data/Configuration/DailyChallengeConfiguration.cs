using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Data.Configuration;

internal sealed class DailyChallengeConfiguration : IEntityTypeConfiguration<DailyChallenge>
{
    public void Configure(EntityTypeBuilder<DailyChallenge> builder)
    {
        builder.HasKey(x => x.Id);

        // One challenge per day. Concurrent lazy creation relies on this to detect the race.
        builder.HasIndex(x => x.Date).IsUnique();
        builder.HasIndex(x => x.Number).IsUnique();

        builder.HasMany(x => x.Songs)
            .WithOne(x => x.DailyChallenge)
            .HasForeignKey(x => x.DailyChallengeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DailyChallengeSongConfiguration : IEntityTypeConfiguration<DailyChallengeSong>
{
    public void Configure(EntityTypeBuilder<DailyChallengeSong> builder)
    {
        builder.HasKey(x => x.Id);

        builder.HasIndex(x => new { x.DailyChallengeId, x.Position }).IsUnique();

        // Used by the "not repeated within 60 days" lookup.
        builder.HasIndex(x => x.SongId);

        builder.HasOne(x => x.Song)
            .WithMany()
            .HasForeignKey(x => x.SongId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DailyChallengeResultConfiguration : IEntityTypeConfiguration<DailyChallengeResult>
{
    public void Configure(EntityTypeBuilder<DailyChallengeResult> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.PlayerKey).HasMaxLength(64);
        builder.Property(x => x.Marks).HasMaxLength(DailyChallenge.SongCount).IsRequired();
        builder.Ignore(x => x.Score);

        // One result per challenge per player (user or anonymous browser).
        builder.HasIndex(x => new { x.DailyChallengeId, x.UserId })
            .IsUnique()
            .HasFilter("\"UserId\" IS NOT NULL");
        builder.HasIndex(x => new { x.DailyChallengeId, x.PlayerKey })
            .IsUnique()
            .HasFilter("\"PlayerKey\" IS NOT NULL");

        // Streak/statistics lookups per user.
        builder.HasIndex(x => new { x.UserId, x.ChallengeDate });

        builder.HasOne(x => x.DailyChallenge)
            .WithMany()
            .HasForeignKey(x => x.DailyChallengeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
