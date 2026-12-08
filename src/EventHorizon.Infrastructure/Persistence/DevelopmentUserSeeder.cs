using EventHorizon.Application.Options;
using EventHorizon.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventHorizon.Infrastructure.Persistence;

public interface IDevelopmentUserSeeder
{
    Task SeedDevelopmentUsersAsync(CancellationToken cancellationToken = default);
}

public sealed class DevelopmentUserSeeder(
    EventHorizonDbContext dbContext,
    IPasswordHasher<AppUser> passwordHasher,
    IHostEnvironment hostEnvironment,
    IOptions<DemoSeedOptions> demoOptions,
    ILogger<DevelopmentUserSeeder> logger) : IDevelopmentUserSeeder
{
    public async Task SeedDevelopmentUsersAsync(CancellationToken cancellationToken = default)
    {
        if (!hostEnvironment.IsDevelopment())
        {
            if (demoOptions.Value.Enabled)
            {
                logger.LogWarning(
                    "DemoAuth:Enabled is true in non-development environment '{Environment}'. Skipping demo account seeding.",
                    hostEnvironment.EnvironmentName);
            }
            return;
        }

        if (!demoOptions.Value.Enabled)
            return;

        var configuredUsers = demoOptions.Value.Users;
        if (configuredUsers.Count == 0)
            return;

        var existing = await dbContext.Users
            .AsNoTracking()
            .Select(u => u.Username)
            .ToListAsync(cancellationToken);

        var existingSet = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        var added = 0;

        foreach (var seed in configuredUsers)
        {
            var username = seed.Username.Trim();
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(seed.Password))
                continue;

            if (existingSet.Contains(username))
                continue;

            var user = new AppUser
            {
                Username = username,
                DisplayName = string.IsNullOrWhiteSpace(seed.DisplayName) ? username : seed.DisplayName.Trim(),
                Role = seed.Role,
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
            user.PasswordHash = passwordHasher.HashPassword(user, seed.Password);

            dbContext.Users.Add(user);
            existingSet.Add(username);
            added++;
        }

        if (added > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Seeded {Count} development-only user account(s).", added);
        }
    }
}
