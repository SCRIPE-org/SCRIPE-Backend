using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Admin Passkey Repository component within the identity, billing, or system layers.
/// </summary>
public class AdminPasskeyRepository : Repository<AdminPasskey, Guid>, IAdminPasskeyRepository
{
    public AdminPasskeyRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<AdminPasskey?> GetByCredentialIdAsync(
        string credentialId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable().FirstOrDefaultAsync(p => p.CredentialId == credentialId, ct);
    }

    public async Task<List<AdminPasskey>> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(p => p.AdminId == adminId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<bool> CredentialExistsAsync(
        string credentialId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable().AnyAsync(p => p.CredentialId == credentialId, ct);
    }

    public async Task<List<AdminPasskey>> GetByAdminUserHandleAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable().Where(p => p.AdminId == adminId && !p.IsDeleted).ToListAsync(ct);
    }
}
