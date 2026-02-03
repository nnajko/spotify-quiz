using Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Application.Common.Interfaces;

public interface IApplicationDbContext
{
    public DbSet<Song> Songs { get; }
    public DbSet<User> Users { get; }
    public DbSet<RefreshToken> RefreshTokens { get; }
    public DbSet<Section> Sections { get; }
    public DbSet<Question> Questions { get; }
    public DbSet<Quiz> Quizzes { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}