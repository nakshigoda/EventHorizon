using EventHorizon.Application.Contracts.Auth;

namespace EventHorizon.Application.Interfaces;

public interface IAuthService
{
    Task<AuthUserDto?> ValidateCredentialsAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<AuthUserDto?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default);
}
