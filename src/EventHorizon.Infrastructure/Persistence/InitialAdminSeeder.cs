using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace EventHorizon.Infrastructure.Persistence;

public interface IInitialAdminSeeder
{
    Task EnsureInitialAdminAsync(CancellationToken cancellationToken = default);
}

public sealed class InitialAdminSeeder(
    EventHorizonDbContext dbContext,
    IPasswordHasher<AppUser> passwordHasher,
    IConfiguration configuration,
    ILogger<InitialAdminSeeder> logger) : IInitialAdminSeeder
{
    public async Task EnsureInitialAdminAsync(CancellationToken cancellationToken = default)
    {
        if (await dbContext.Users.AnyAsync(cancellationToken))
            return;

        var password = configuration["EVENTHORIZON_BOOTSTRAP_ADMIN_PASSWORD"];
        if (string.IsNullOrWhiteSpace(password))
            return;

        if (password.Length < 12)
        {
            logger.LogWarning(
                "EVENTHORIZON_BOOTSTRAP_ADMIN_PASSWORD is shorter than 12 characters; skipping initial admin bootstrap.");
            return;
        }

        var rawUsername = configuration["EVENTHORIZON_BOOTSTRAP_ADMIN_USERNAME"];
        var username = string.IsNullOrWhiteSpace(rawUsername) ? "admin" : rawUsername.Trim();

        var rawDisplayName = configuration["EVENTHORIZON_BOOTSTRAP_ADMIN_DISPLAY_NAME"];
        var displayName = string.IsNullOrWhiteSpace(rawDisplayName)
            ? "System Administrator"
            : rawDisplayName.Trim();

        var admin = new AppUser
        {
            Username = username,
            DisplayName = displayName,
            Role = UserRole.Admin,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
        admin.PasswordHash = passwordHasher.HashPassword(admin, password);

        dbContext.Users.Add(admin);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Bootstrapped initial administrator account '{Username}' on empty database.",
            username);
    }
}
