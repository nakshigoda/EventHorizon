using EventHorizon.Application.Contracts.Auth;
using EventHorizon.Application.Exceptions;
using EventHorizon.Application.Interfaces;
using EventHorizon.Domain.Entities;
using EventHorizon.Domain.Enums;
using EventHorizon.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EventHorizon.Infrastructure.Services;

public sealed class UserService(
    EventHorizonDbContext dbContext,
    IPasswordHasher<AppUser> passwordHasher) : IUserService
{
    public async Task<IReadOnlyList<UserSummaryDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.Users
            .AsNoTracking()
            .OrderBy(u => u.Username)
            .Select(u => new UserSummaryDto(
                u.Id,
                u.Username,
                u.DisplayName,
                u.Role,
                u.IsActive,
                u.CreatedAt,
                u.LastLoginAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<UserSummaryDto> CreateAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var username = request.Username.Trim();
        var displayName = request.DisplayName.Trim();

        if (string.IsNullOrWhiteSpace(username))
            throw new RequestValidationException("Username is required.");

        if (string.IsNullOrWhiteSpace(displayName))
            throw new RequestValidationException("DisplayName is required.");

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
            throw new RequestValidationException("Password must be at least 8 characters.");

        if (!Enum.IsDefined(request.Role))
            throw new RequestValidationException($"Invalid role '{request.Role}'.");

        var normalizedLower = username.ToLowerInvariant();
        var exists = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.Username.ToLower() == normalizedLower, cancellationToken);

        if (exists)
            throw new ConflictException($"A user named '{username}' already exists.");

        var user = new AppUser
        {
            Username = username,
            DisplayName = displayName,
            Role = request.Role,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        dbContext.Users.Add(user);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            throw new ConflictException($"A user named '{username}' already exists.");
        }

        return new UserSummaryDto(
            user.Id,
            user.Username,
            user.DisplayName,
            user.Role,
            user.IsActive,
            user.CreatedAt,
            user.LastLoginAt);
    }

    public async Task<UserSummaryDto?> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        Guid actingUserId,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
            return null;

        if (request.Role.HasValue && !Enum.IsDefined(request.Role.Value))
            throw new RequestValidationException($"Invalid role '{request.Role.Value}'.");

        if (user.Id == actingUserId)
        {
            if (request.IsActive == false)
                throw new ConflictException("You cannot deactivate your own account.");
            if (request.Role.HasValue && request.Role.Value != UserRole.Admin)
                throw new ConflictException("You cannot demote your own Admin role.");
        }

        var leavingAdmin =
            user.Role == UserRole.Admin &&
            user.IsActive &&
            ((request.Role.HasValue && request.Role.Value != UserRole.Admin) || request.IsActive == false);

        if (leavingAdmin)
        {
            var otherActiveAdmins = await dbContext.Users
                .AsNoTracking()
                .CountAsync(u => u.Id != user.Id && u.Role == UserRole.Admin && u.IsActive, cancellationToken);

            if (otherActiveAdmins == 0)
                throw new ConflictException("At least one active Admin account must remain.");
        }

        if (request.DisplayName is not null)
        {
            var trimmed = request.DisplayName.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                throw new RequestValidationException("DisplayName cannot be empty.");
            user.DisplayName = trimmed;
        }

        if (request.Role.HasValue)
            user.Role = request.Role.Value;

        if (request.IsActive.HasValue)
            user.IsActive = request.IsActive.Value;

        await dbContext.SaveChangesAsync(cancellationToken);

        return new UserSummaryDto(
            user.Id,
            user.Username,
            user.DisplayName,
            user.Role,
            user.IsActive,
            user.CreatedAt,
            user.LastLoginAt);
    }
}
