using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for <see cref="DeviceRegistration"/> — multi-device management and
/// push-token storage for the Flutter Coach App and admin sessions.
/// </summary>
public class DeviceRegistrationRepository
    : Repository<DeviceRegistration, Guid>,
        IDeviceRegistrationRepository
{
    public DeviceRegistrationRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<DeviceRegistration?> GetByDeviceIdentifierAsync(
        string deviceIdentifier,
        CancellationToken ct = default
    ) => await AsQueryable().FirstOrDefaultAsync(d => d.DeviceIdentifier == deviceIdentifier, ct);

    public async Task<IReadOnlyList<DeviceRegistration>> GetActiveForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(d => d.AdminId == adminId && !d.IsRevoked)
            .OrderByDescending(d => d.LastSeenAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<DeviceRegistration>> GetActiveForUserAsync(
        Guid userId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(d => d.UserId == userId && !d.IsRevoked)
            .OrderByDescending(d => d.LastSeenAt)
            .ToListAsync(ct);
}
