using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// DeviceRegistration repository interface.
/// Handles multi-device management and push-token storage for admins and users.
/// </summary>
public interface IDeviceRegistrationRepository : IRepository<DeviceRegistration, Guid>
{
    Task<DeviceRegistration?> GetByDeviceIdentifierAsync(
        string deviceIdentifier,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<DeviceRegistration>> GetActiveForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<DeviceRegistration>> GetActiveForUserAsync(
        Guid userId,
        CancellationToken ct = default
    );
}
