using Core.Domain.Entities;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.BackgroundJobs;

/// <summary>
/// Internal tenant purge exclusions for <see cref="IdentitySoftDeleteCleanupJob"/>.
/// </summary>
public partial class IdentitySoftDeleteCleanupJob
{
    private async Task<Guid[]> GetInternalTenantIdArrayAsync(CancellationToken ct)
    {
        var ids = new HashSet<Guid>();

        var dbInternalIds = await Context
            .Tenants.IgnoreQueryFilters()
            .Where(t => t.Kind == TenantKind.Internal)
            .Select(t => t.Id)
            .ToListAsync(ct);
        foreach (var id in dbInternalIds)
            ids.Add(id);

        if (_tenantInfoResolver is not null)
        {
            var resolved = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
            foreach (var id in resolved)
                ids.Add(id);
        }

        return [.. ids];
    }

    /// <inheritdoc />
    protected override async Task<IQueryable<TEntity>> ApplyPurgeExclusionsAsync<TEntity>(
        IQueryable<TEntity> query,
        CancellationToken ct
    )
    {
        var internalIds = await GetInternalTenantIdArrayAsync(ct);

        if (query is IQueryable<Tenant> tenantQ)
        {
            return (IQueryable<TEntity>)
                tenantQ.Where(t => t.Kind != TenantKind.Internal && !internalIds.Contains(t.Id));
        }

        if (query is IQueryable<Admin> adminQ)
        {
            return (IQueryable<TEntity>)
                adminQ.Where(a =>
                    !a.IsProtected
                    && !a.IsLastSuperAdminInTenant
                    && (!a.TenantId.HasValue || !internalIds.Contains(a.TenantId.Value))
                );
        }

        if (query is IQueryable<Role> roleQ)
        {
            return (IQueryable<TEntity>)
                roleQ.Where(r =>
                    r.IsDeletable
                    && !r.IsTenantSuperAdmin
                    && !r.IsDefaultRole
                    && !r.IsPermissionLocked
                    && (!r.TenantId.HasValue || !internalIds.Contains(r.TenantId.Value))
                );
        }

        if (query is IQueryable<CustomerAccount> userQ)
        {
            return (IQueryable<TEntity>)userQ.Where(u => !internalIds.Contains(u.TenantId));
        }

        if (query is IQueryable<TenantSettings> settingsQ)
        {
            return (IQueryable<TEntity>)settingsQ.Where(ts => !internalIds.Contains(ts.TenantId));
        }

        if (query is IQueryable<TenantPermission> tenantPermQ)
        {
            return (IQueryable<TEntity>)tenantPermQ.Where(tp => !internalIds.Contains(tp.TenantId));
        }

        if (query is IQueryable<TenantMenuOverride> menuOverrideQ)
        {
            return (IQueryable<TEntity>)
                menuOverrideQ.Where(tmo =>
                    !tmo.TenantId.HasValue || !internalIds.Contains(tmo.TenantId.Value)
                );
        }

        if (query is IQueryable<AdminRole> adminRoleQ)
        {
            return (IQueryable<TEntity>)
                adminRoleQ.Where(ar =>
                    (!ar.TenantId.HasValue || !internalIds.Contains(ar.TenantId.Value))
                    && !Context
                        .Admins.IgnoreQueryFilters()
                        .Any(a =>
                            a.Id == ar.AdminId
                            && a.TenantId.HasValue
                            && internalIds.Contains(a.TenantId.Value)
                        )
                    && !Context
                        .Roles.IgnoreQueryFilters()
                        .Any(r =>
                            r.Id == ar.RoleId
                            && r.TenantId.HasValue
                            && internalIds.Contains(r.TenantId.Value)
                        )
                );
        }

        if (query is IQueryable<RolePermission> rolePermQ)
        {
            return (IQueryable<TEntity>)
                rolePermQ.Where(rp =>
                    !Context
                        .Roles.IgnoreQueryFilters()
                        .Any(r =>
                            r.Id == rp.RoleId
                            && r.TenantId.HasValue
                            && internalIds.Contains(r.TenantId.Value)
                        )
                );
        }

        if (query is IQueryable<RoleMenuItem> roleMenuQ)
        {
            return (IQueryable<TEntity>)
                roleMenuQ.Where(rm =>
                    !Context
                        .Roles.IgnoreQueryFilters()
                        .Any(r =>
                            r.Id == rm.RoleId
                            && r.TenantId.HasValue
                            && internalIds.Contains(r.TenantId.Value)
                        )
                );
        }

        if (query is IQueryable<RefreshToken> refreshTokenQ)
        {
            return (IQueryable<TEntity>)
                refreshTokenQ.Where(rt =>
                    (
                        !rt.AdminId.HasValue
                        || !Context
                            .Admins.IgnoreQueryFilters()
                            .Any(a =>
                                a.Id == rt.AdminId.Value
                                && a.TenantId.HasValue
                                && internalIds.Contains(a.TenantId.Value)
                            )
                    )
                    && (
                        !rt.CustomerAccountId.HasValue
                        || !Context
                            .CustomerAccounts.IgnoreQueryFilters()
                            .Any(u =>
                                u.Id == rt.CustomerAccountId.Value
                                && internalIds.Contains(u.TenantId)
                            )
                    )
                );
        }

        if (query is IQueryable<OtpCode> otpQ)
        {
            return (IQueryable<TEntity>)
                otpQ.Where(o =>
                    (
                        !o.AdminId.HasValue
                        || !Context
                            .Admins.IgnoreQueryFilters()
                            .Any(a =>
                                a.Id == o.AdminId.Value
                                && a.TenantId.HasValue
                                && internalIds.Contains(a.TenantId.Value)
                            )
                    )
                    && (
                        !o.CustomerAccountId.HasValue
                        || !Context
                            .CustomerAccounts.IgnoreQueryFilters()
                            .Any(u =>
                                u.Id == o.CustomerAccountId.Value
                                && internalIds.Contains(u.TenantId)
                            )
                    )
                );
        }

        if (query is IQueryable<WebhookSubscription> webhookQ)
        {
            return (IQueryable<TEntity>)
                webhookQ.Where(w =>
                    !w.TenantId.HasValue || !internalIds.Contains(w.TenantId.Value)
                );
        }

        return query;
    }
}
