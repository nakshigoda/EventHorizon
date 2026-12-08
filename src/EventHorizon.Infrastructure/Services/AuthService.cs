using EventHorizon.Application.Contracts.Auth;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Entities;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EventHorizon.Infrastructure.Services;

public sealed class AuthService(
    EventHorizonDbContext dbContext,
    IPasswordHasher<AppUser> passwordHasher) : IAuthService
{
    public async Task<AuthUserDto?> ValidateCredentialsAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedUsername = request.Username.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedUsername) || string.IsNullOrEmpty(request.Password))
            return null;

        var user = await dbContext.Users
            .FirstOrDefaultAsync(u => u.Username.ToLower() == normalizedUsername, cancellationToken);

        if (user is null || !user.IsActive)
            return null;

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
            return null;

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        }

        user.LastLoginAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new AuthUserDto(user.Id, user.Username, user.DisplayName, user.Role);
    }

    public async Task<AuthUserDto?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, cancellationToken);

        return user is null
            ? null
            : new AuthUserDto(user.Id, user.Username, user.DisplayName, user.Role);
    }
}
