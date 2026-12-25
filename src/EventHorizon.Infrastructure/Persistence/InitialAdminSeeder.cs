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

        var added = 0;

        added += TryAddUser(
            defaultUsername: "admin",
            usernameKey: "EVENTHORIZON_BOOTSTRAP_ADMIN_USERNAME",
            displayNameKey: "EVENTHORIZON_BOOTSTRAP_ADMIN_DISPLAY_NAME",
            defaultDisplayName: "System Administrator",
            passwordKey: "EVENTHORIZON_BOOTSTRAP_ADMIN_PASSWORD",
            role: UserRole.Admin);

        added += TryAddUser(
            defaultUsername: "analyst",
            usernameKey: "EVENTHORIZON_BOOTSTRAP_ANALYST_USERNAME",
            displayNameKey: "EVENTHORIZON_BOOTSTRAP_ANALYST_DISPLAY_NAME",
            defaultDisplayName: "Security Analyst",
            passwordKey: "EVENTHORIZON_BOOTSTRAP_ANALYST_PASSWORD",
            role: UserRole.SecurityAnalyst);

        added += TryAddUser(
            defaultUsername: "viewer",
            usernameKey: "EVENTHORIZON_BOOTSTRAP_VIEWER_USERNAME",
            displayNameKey: "EVENTHORIZON_BOOTSTRAP_VIEWER_DISPLAY_NAME",
            defaultDisplayName: "Audit Viewer",
            passwordKey: "EVENTHORIZON_BOOTSTRAP_VIEWER_PASSWORD",
            role: UserRole.Viewer);

        if (added > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Bootstrapped {Count} initial user account(s) on empty database.", added);
        }
    }

    private int TryAddUser(
        string defaultUsername,
        string usernameKey,
        string displayNameKey,
        string defaultDisplayName,
        string passwordKey,
        UserRole role)
    {
        var password = configuration[passwordKey];
        if (string.IsNullOrWhiteSpace(password))
            return 0;

        if (password.Length < 8)
        {
            logger.LogWarning(
                "{PasswordKey} is shorter than 8 characters; skipping bootstrap for {Role}.",
                passwordKey,
                role);
            return 0;
        }

        var rawUsername = configuration[usernameKey];
        var username = string.IsNullOrWhiteSpace(rawUsername) ? defaultUsername : rawUsername.Trim();

        var rawDisplayName = configuration[displayNameKey];
        var displayName = string.IsNullOrWhiteSpace(rawDisplayName) ? defaultDisplayName : rawDisplayName.Trim();

        var user = new AppUser
        {
            Username = username,
            DisplayName = displayName,
            Role = role,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        dbContext.Users.Add(user);
        return 1;
    }
}
