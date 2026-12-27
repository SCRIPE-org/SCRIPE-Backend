using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// DeviceRegistration repository interface.
/// Handles multi-device management and push-token storage for operational users and customer accounts.
/// </summary>
public interface IDeviceRegistrationRepository : IRepository<DeviceRegistration, Guid>
{
    /// <summary>Gets a device registration by its device identifier scoped to the caller's tenant.</summary>
    Task<DeviceRegistration?> GetByDeviceIdentifierAsync(
        string deviceIdentifier,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Lists active device registrations for an operator.</summary>
    Task<IReadOnlyList<DeviceRegistration>> GetActiveForUserAsync(
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>Lists active device registrations for a user.</summary>
    Task<IReadOnlyList<DeviceRegistration>> GetActiveForCustomerAccountAsync(
        Guid customerAccountId,
        CancellationToken ct = default
    );
}
