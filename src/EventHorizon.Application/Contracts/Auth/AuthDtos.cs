using System.ComponentModel.DataAnnotations;
using EventHorizon.Domain.Enums;

namespace EventHorizon.Application.Contracts.Auth;

public sealed record LoginRequest(
    [Required, MaxLength(64)] string Username,
    [Required, MaxLength(128)] string Password);

public sealed record AuthUserDto(
    Guid Id,
    string Username,
    string DisplayName,
    UserRole Role);

public sealed record UserSummaryDto(
    Guid Id,
    string Username,
    string DisplayName,
    UserRole Role,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastLoginAt);

public sealed record CreateUserRequest(
    [Required, MaxLength(64)] string Username,
    [Required, MaxLength(128)] string DisplayName,
    [Required, MinLength(8), MaxLength(128)] string Password,
    UserRole Role);

public sealed record UpdateUserRequest(
    [MaxLength(128)] string? DisplayName,
    UserRole? Role,
    bool? IsActive);
