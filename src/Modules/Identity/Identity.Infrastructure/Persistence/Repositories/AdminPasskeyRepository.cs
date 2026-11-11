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
        if (string.IsNullOrWhiteSpace(credentialId))
            return null;

        var (b64Url, standardPadded, standardUnpadded, b64UrlPadded, raw) =
            NormalizeCredentialId(credentialId);

        return await AsQueryable().FirstOrDefaultAsync(
            p =>
                !p.IsDeleted
                && (
                    p.CredentialId == raw
                    || p.CredentialId == b64Url
                    || p.CredentialId == standardPadded
                    || p.CredentialId == standardUnpadded
                    || p.CredentialId == b64UrlPadded
                ),
            ct
        );
    }

    public async Task<List<AdminPasskey>> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(p => p.AdminId == adminId && !p.IsDeleted)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<bool> CredentialExistsAsync(
        string credentialId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(credentialId))
            return false;

        var (b64Url, standardPadded, standardUnpadded, b64UrlPadded, raw) =
            NormalizeCredentialId(credentialId);

        return await AsQueryable().AnyAsync(
            p =>
                !p.IsDeleted
                && (
                    p.CredentialId == raw
                    || p.CredentialId == b64Url
                    || p.CredentialId == standardPadded
                    || p.CredentialId == standardUnpadded
                    || p.CredentialId == b64UrlPadded
                ),
            ct
        );
    }

    private static (
        string b64Url,
        string standardPadded,
        string standardUnpadded,
        string b64UrlPadded,
        string raw
    ) NormalizeCredentialId(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return (string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);

        var raw = input.Trim();
        var b64Url = raw.TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var standardUnpadded = b64Url.Replace('-', '+').Replace('_', '/');
        var rem = standardUnpadded.Length % 4;
        var standardPadded =
            rem > 0
                ? standardUnpadded.PadRight(standardUnpadded.Length + (4 - rem), '=')
                : standardUnpadded;
        var b64UrlPadded =
            rem > 0 ? b64Url.PadRight(b64Url.Length + (4 - rem), '=') : b64Url;

        return (b64Url, standardPadded, standardUnpadded, b64UrlPadded, raw);
    }

    public async Task<List<AdminPasskey>> GetByAdminUserHandleAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable().Where(p => p.AdminId == adminId && !p.IsDeleted).ToListAsync(ct);
    }
}
