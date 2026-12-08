using EventHorizon.Application.Contracts.Auth;

namespace EventHorizon.Application.Interfaces;

public interface IUserService
{
    Task<IReadOnlyList<UserSummaryDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<UserSummaryDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default);
    Task<UserSummaryDto?> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        Guid actingUserId,
        CancellationToken cancellationToken = default);
}
