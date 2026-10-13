using Application.Abstractions.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Infrastructure.Options;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Data;

internal sealed partial class DatabaseSeeder(
    ApplicationDbContext context,
    IPasswordHasher passwordHasher,
    IOptions<DefaultUserOptions> options,
    ILogger<DatabaseSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await SeedDefaultUserAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task SeedDefaultUserAsync(CancellationToken cancellationToken)
    {
        DefaultUserOptions defaultUser = options.Value;

        if (await context.Users.AnyAsync(u => u.Email == defaultUser.Email, cancellationToken).ConfigureAwait(false))
        {
            LogUserAlreadyExists(logger);
            return;
        }

        var user = new User
        {
            Email = defaultUser.Email,
            PasswordHash = passwordHasher.Hash(defaultUser.Password),
            FirstName = defaultUser.FirstName,
            LastName = defaultUser.LastName,
            Role = UserRole.Admin, // Default seeded user is an admin
            // Configured by the operator, so no verification email is needed (login requires it)
            EmailVerifiedOnUtc = DateTimeOffset.UtcNow
        };

        context.Users.Add(user);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        LogAdminUserCreated(logger, defaultUser.Email);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Default user already exists, skipping seed")]
    private static partial void LogUserAlreadyExists(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Admin user created: {Email}")]
    private static partial void LogAdminUserCreated(ILogger logger, string email);
}