using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Signup Content Settings Repository component within the identity, billing, or system layers.
/// </summary>
public class SignupContentSettingsRepository
    : Repository<SignupContentSettings, Guid>,
        ISignupContentSettingsRepository
{
    private readonly EntitlementsDbContext _db;

    public SignupContentSettingsRepository(EntitlementsDbContext context)
        : base(context)
    {
        _db = context;
    }

    public async Task<SignupContentSettings?> GetDefaultAsync(CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(s => s.Key == "default", ct);
    }

    public async Task UpsertAsync(string contentMode, CancellationToken ct = default)
    {
        var existing = await _db.SignupContentSettings.FirstOrDefaultAsync(
            s => s.Key == "default",
            ct
        );

        if (existing is null)
        {
            _db.SignupContentSettings.Add(
                new SignupContentSettings
                {
                    Id = Guid.NewGuid(),
                    Key = "default",
                    ContentMode = contentMode,
                }
            );
        }
        else
        {
            existing.ContentMode = contentMode;
        }
    }
}
