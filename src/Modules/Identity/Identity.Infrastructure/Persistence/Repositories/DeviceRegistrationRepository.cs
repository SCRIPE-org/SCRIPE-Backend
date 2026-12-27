using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="DeviceRegistration"/> — multi-device management and
/// push-token storage for the Flutter Coach App and user sessions.
/// </summary>
public class DeviceRegistrationRepository
    : Repository<DeviceRegistration, Guid>,
        IDeviceRegistrationRepository
{
    /// <summary>
    /// Initializes a new instance of <see cref="DeviceRegistrationRepository"/>.
    /// </summary>
    public DeviceRegistrationRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<DeviceRegistration?> GetByDeviceIdentifierAsync(
        string deviceIdentifier,
        Guid? tenantId,
        CancellationToken ct = default
    ) =>
        await AsQueryable()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                d =>
                    !d.IsDeleted
                    && d.TenantId == tenantId
                    && d.DeviceIdentifier == deviceIdentifier,
                ct
            );

    /// <inheritdoc />
    public async Task<IReadOnlyList<DeviceRegistration>> GetActiveForUserAsync(
        Guid userId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(d => d.UserId == userId && !d.IsRevoked)
            .OrderByDescending(d => d.LastSeenAt)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<DeviceRegistration>> GetActiveForCustomerAccountAsync(
        Guid customerAccountId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(d => d.CustomerAccountId == customerAccountId && !d.IsRevoked)
            .OrderByDescending(d => d.LastSeenAt)
            .ToListAsync(ct);
}
