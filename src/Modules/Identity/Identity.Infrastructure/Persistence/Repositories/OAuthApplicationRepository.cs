using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the O Auth Application Repository component within the identity, billing, or system layers.
/// </summary>
public class OAuthApplicationRepository
    : Repository<OAuthApplication, Guid>,
        IOAuthApplicationRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="OAuthApplicationRepository"/>.
    /// </summary>
    public OAuthApplicationRepository(IdentityDbContext context)
        : base(context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<OAuthApplication?> GetByClientIdForAuthorizationAsync(
        string clientId,
        Guid? userTenantId,
        CancellationToken ct = default
    )
    {
        // The OIDC login uses the named OidcSession cookie, not the API's default JWT
        // scheme. Resolve the tenant from that authenticated principal in the caller and
        // apply the scope explicitly here. Ignore the ambient EF filters only for this
        // exact client lookup; never let a tenant-specific client be used by another
        // tenant, and preserve soft-delete filtering explicitly.
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "OAuthApplicationRepository.GetByClientIdForAuthorization"
        );
        return await _context
            .OAuthApplications.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                application =>
                    application.ClientId == clientId
                    && !application.IsDeleted
                    && (!application.TenantId.HasValue || application.TenantId == userTenantId),
                ct
            );
    }

    /// <inheritdoc />
    public async Task<OAuthApplication?> GetByClientIdIgnoreFiltersAsync(
        string clientId,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "OAuthApplicationRepository.GetByClientIdIgnoreFilters"
        );
        return await _context
            .OAuthApplications.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(oa => !oa.IsDeleted && oa.ClientId == clientId, ct);
    }

    /// <inheritdoc />
    public async Task<OAuthApplication?> GetBySamlSpEntityIdAsync(
        string entityId,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "OAuthApplicationRepository.GetBySamlSpEntityId"
        );
        return await _context
            .OAuthApplications.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(oa => !oa.IsDeleted && oa.SamlSpEntityId == entityId, ct);
    }

    /// <inheritdoc />
    public async Task<OAuthApplication?> GetBySamlSpEntityIdForAuthorizationAsync(
        string entityId,
        Guid? userTenantId,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "OAuthApplicationRepository.GetBySamlSpEntityIdForAuthorization"
        );
        return await _context
            .OAuthApplications.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                oa =>
                    !oa.IsDeleted
                    && oa.SamlSpEntityId == entityId
                    && (!oa.TenantId.HasValue || oa.TenantId == userTenantId),
                ct
            );
    }

    /// <inheritdoc />
    public async Task<bool> SamlSpEntityIdExistsAsync(
        string entityId,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "OAuthApplicationRepository.SamlSpEntityIdExists"
        );
        return await _context
            .OAuthApplications.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                oa =>
                    !oa.IsDeleted
                    && oa.SamlSpEntityId == entityId
                    && (!excludeId.HasValue || oa.Id != excludeId.Value),
                ct
            );
    }

    /// <inheritdoc />
    public async Task<bool> ClientIdExistsAsync(string clientId, CancellationToken ct = default)
    {
        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.PreAuthLookup,
            "OAuthApplicationRepository.ClientIdExists"
        );
        return await _context
            .OAuthApplications.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(oa => !oa.IsDeleted && oa.ClientId == clientId, ct);
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<OAuthApplication> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().AsQueryable();

        if (tenantId.HasValue)
        {
            query = query.Where(oa => oa.TenantId == tenantId.Value);
        }
        else
        {
            query = query.Where(oa => oa.TenantId == null);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(new OAuthAppSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(oa => oa.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    /// <inheritdoc />
    public async Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        using var rlsScope = RlsElevationScope.BeginAmbient(
            RlsElevationReason.IdentityResolution,
            "OAuthApplicationRepository.CountByTenantId"
        );
        return await _context
            .OAuthApplications.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(oa => !oa.IsDeleted && oa.TenantId == tenantId)
            .CountAsync(ct);
    }
}
