using Infrastructure.Data;
using Infrastructure.Options;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Serilog;

namespace Infrastructure.Infrastructure;

public static class HostExtensions
{
    /// <summary>
    /// Applies pending EF Core migrations using the full application's service provider.
    /// Use this when Quartz persistent storage is not enabled.
    /// </summary>
    public static void ApplyMigrations(this IHost app)
    {
        using var scope = app.Services.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        dbContext.Database.Migrate();
    }

    /// <summary>
    /// Applies pending EF Core migrations before the full application starts.
    /// This is useful when services like Quartz need the database to exist at startup.
    /// </summary>
    public static void ApplyMigrations(this IHostApplicationBuilder builder)
    {
        var connectionString = builder.Configuration
            .GetSection(DbOptions.SectionName)
            .Get<DbOptions>()?.ConnectionString;

        if (string.IsNullOrEmpty(connectionString))
        {
            throw new InvalidOperationException(
                $"Database connection string not found. Ensure '{DbOptions.SectionName}:ConnectionString' is configured.");
        }

        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
        optionsBuilder.UseNpgsql(connectionString);
        optionsBuilder.ConfigureWarnings(w =>
            w.Ignore(RelationalEventId.PendingModelChangesWarning));

        using var dbContext = new ApplicationDbContext(optionsBuilder.Options);
        dbContext.Database.Migrate();
    }

    /// <summary>
    /// Seeds the database with initial data including the default user.
    /// </summary>
    public static async Task SeedDatabaseAsync(this IHost app)
    {
        using IServiceScope scope = app.Services.CreateScope();
        DatabaseSeeder seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
        await seeder.SeedAsync().ConfigureAwait(false);
    }
}