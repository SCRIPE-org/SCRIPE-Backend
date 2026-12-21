using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// DeviceRegistration repository interface.
/// Handles multi-device management and push-token storage for admins and users.
/// </summary>
public interface IDeviceRegistrationRepository : IRepository<DeviceRegistration, Guid>
{
    /// <summary>Gets a device registration by its device identifier scoped to the caller's tenant.</summary>
    Task<DeviceRegistration?> GetByDeviceIdentifierAsync(
        string deviceIdentifier,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Lists active device registrations for an administrator.</summary>
    Task<IReadOnlyList<DeviceRegistration>> GetActiveForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>Lists active device registrations for a user.</summary>
    Task<IReadOnlyList<DeviceRegistration>> GetActiveForCustomerAccountAsync(
        Guid userId,
        CancellationToken ct = default
    );
}
