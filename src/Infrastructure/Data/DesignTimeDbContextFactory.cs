using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Infrastructure.Data;

/// <summary>
/// Design-time factory for EF Core CLI tools (migrations, database update, etc.)
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();

        // Use a default connection string for design-time operations
        optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=spotify_quiz;Username=spotify_quiz;Password=spotify_quiz_dev");

        // Suppress the pending model changes warning for design-time operations
        optionsBuilder.ConfigureWarnings(w =>
            w.Ignore(RelationalEventId.PendingModelChangesWarning));

        return new ApplicationDbContext(optionsBuilder.Options);
    }
}
