using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Infrastructure.Services;

/// <summary>
/// Server-side authoritative reader for active <c>OrganizationCore.TeamMembership</c> records.
/// </summary>
public sealed class TeamMembershipReader : ITeamMembershipReader
{
    private readonly OrganizationCoreDbContext _db;
    private readonly IRlsElevationScope? _rlsElevation;

    public TeamMembershipReader(
        OrganizationCoreDbContext db,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _db = db;
        _rlsElevation = rlsElevation;
    }

    private IDisposable BeginResolution(string operation) =>
        _rlsElevation?.Begin(RlsElevationReason.IdentityResolution, operation)
        ?? RlsElevationScope.BeginAmbient(RlsElevationReason.IdentityResolution, operation);

    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> GetMemberTeamIdsAsync(
        Guid tenantId,
        Guid adminId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || adminId == Guid.Empty)
        {
            return new HashSet<Guid>();
        }

        using var scope = BeginResolution("TeamMembershipReader.GetMemberTeamIdsAsync");
        var now = DateTime.UtcNow;

        var teamIds = await _db
            .TeamMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m =>
                m.TenantId == tenantId
                && m.AdminId == adminId
                && !m.IsDeleted
                && m.IsActive
                && m.RevokedAtUtc == null
                && m.ValidFromUtc <= now
                && (m.ValidToUtc == null || m.ValidToUtc > now)
                && !m.TeamNavigation.IsDeleted
                && m.TeamNavigation.IsActive
            )
            .Select(m => m.TeamId)
            .Distinct()
            .ToListAsync(ct);

        return teamIds.ToHashSet();
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> GetLedTeamIdsAsync(
        Guid tenantId,
        Guid adminId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || adminId == Guid.Empty)
        {
            return new HashSet<Guid>();
        }

        using var scope = BeginResolution("TeamMembershipReader.GetLedTeamIdsAsync");
        var now = DateTime.UtcNow;

        var teamIds = await _db
            .TeamMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m =>
                m.TenantId == tenantId
                && m.AdminId == adminId
                && m.IsLead
                && !m.IsDeleted
                && m.IsActive
                && m.RevokedAtUtc == null
                && m.ValidFromUtc <= now
                && (m.ValidToUtc == null || m.ValidToUtc > now)
                && !m.TeamNavigation.IsDeleted
                && m.TeamNavigation.IsActive
            )
            .Select(m => m.TeamId)
            .Distinct()
            .ToListAsync(ct);

        return teamIds.ToHashSet();
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> GetLedTeamMemberAdminIdsAsync(
        Guid tenantId,
        Guid leadAdminId,
        CancellationToken ct = default
    )
    {
        var ledTeamIds = await GetLedTeamIdsAsync(tenantId, leadAdminId, ct);
        if (ledTeamIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        using var scope = BeginResolution("TeamMembershipReader.GetLedTeamMemberAdminIdsAsync");
        var now = DateTime.UtcNow;

        var memberAdminIds = await _db
            .TeamMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m =>
                m.TenantId == tenantId
                && ledTeamIds.Contains(m.TeamId)
                && !m.IsDeleted
                && m.IsActive
                && m.RevokedAtUtc == null
                && m.ValidFromUtc <= now
                && (m.ValidToUtc == null || m.ValidToUtc > now)
            )
            .Select(m => m.AdminId)
            .Distinct()
            .ToListAsync(ct);

        return memberAdminIds.ToHashSet();
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<Guid>> GetTeamMemberAdminIdsAsync(
        Guid tenantId,
        Guid teamId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || teamId == Guid.Empty)
        {
            return new HashSet<Guid>();
        }

        using var scope = BeginResolution("TeamMembershipReader.GetTeamMemberAdminIdsAsync");
        var now = DateTime.UtcNow;

        var memberAdminIds = await _db
            .TeamMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m =>
                m.TenantId == tenantId
                && m.TeamId == teamId
                && !m.IsDeleted
                && m.IsActive
                && m.RevokedAtUtc == null
                && m.ValidFromUtc <= now
                && (m.ValidToUtc == null || m.ValidToUtc > now)
            )
            .Select(m => m.AdminId)
            .Distinct()
            .ToListAsync(ct);

        return memberAdminIds.ToHashSet();
    }

    /// <inheritdoc />
    public async Task<Guid?> GetTeamLeadAdminIdAsync(
        Guid tenantId,
        Guid teamId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || teamId == Guid.Empty)
        {
            return null;
        }

        using var scope = BeginResolution("TeamMembershipReader.GetTeamLeadAdminIdAsync");
        var now = DateTime.UtcNow;

        return await _db
            .TeamMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m =>
                m.TenantId == tenantId
                && m.TeamId == teamId
                && m.IsLead
                && !m.IsDeleted
                && m.IsActive
                && m.RevokedAtUtc == null
                && m.ValidFromUtc <= now
                && (m.ValidToUtc == null || m.ValidToUtc > now)
            )
            .OrderBy(m => m.ValidFromUtc)
            .Select(m => (Guid?)m.AdminId)
            .FirstOrDefaultAsync(ct);
    }
}
