
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for the singleton ConnectPlatformSettings record.
/// Thread-safe: EF tracks the single instance per request scope.
/// </summary>
public sealed class ConnectPlatformSettingsRepository : IConnectPlatformSettingsRepository
{
    private readonly EntitlementsDbContext _context;

    public ConnectPlatformSettingsRepository(EntitlementsDbContext context)
    {
        _context = context;
    }

    public Task<ConnectPlatformSettings?> GetAsync(CancellationToken ct = default)
        => _context.ConnectPlatformSettings
            .FirstOrDefaultAsync(ct);

    public void Update(ConnectPlatformSettings settings)
        => _context.ConnectPlatformSettings.Update(settings);

    public async Task AddAsync(ConnectPlatformSettings settings, CancellationToken ct = default)
        => await _context.ConnectPlatformSettings.AddAsync(settings, ct);
}
