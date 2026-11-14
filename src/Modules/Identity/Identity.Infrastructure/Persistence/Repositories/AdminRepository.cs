// FILE-EXCEPTION: file length
using Core.Application.Abstractions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Models;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Admin Repository component within the identity, billing, or system layers.
/// </summary>
public class AdminRepository : Repository<Admin, Guid>, IAdminRepository
{
    private readonly ICurrentUser _currentUser;

    public AdminRepository(IdentityDbContext context, ICurrentUser currentUser)
        : base(context)
    {
        _currentUser = currentUser;
    }

    public async Task<Admin?> GetByUsernameOrEmailAsync(
        string identifier,
        CancellationToken ct = default
    )
    {
        // Do NOT use AsNoTracking here - the login handler needs to update FailedLoginAttempts
        return await AsQueryable()
            .Include(a => a.Tenant)
            .FirstOrDefaultAsync(a => a.Username == identifier || a.Email == identifier, ct);
    }

    public async Task<Admin?> GetByIdentifierForLoginAsync(
        string identifier,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        // IgnoreQueryFilters: This method is called during unauthenticated login flows
        // where CurrentTenantId is null, causing the global tenant filter to silently
        // exclude ALL tenant-scoped admins. We bypass the global filter and apply our
        // own explicit tenant scoping below (lines 30-37).
        var query = AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted)
            .AsQueryable();

        if (tenantId.HasValue)
        {
            // Strict domain isolation: if tenant is specified (subdomain), ONLY allow that tenant's admins
            query = query.Where(a => a.TenantId == tenantId.Value);
        }
        else
        {
            // Strict domain isolation: if no tenant is specified (root domain), ONLY allow System Admins
            query = query.Where(a => a.TenantId == null);
        }

        return await query
            .Where(a => a.Username == identifier || a.Email == identifier)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<Admin?> GetByEmailAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var query = AsQueryable().Include(a => a.Tenant);

        if (tenantId.HasValue)
        {
            // Tenant-scoped: only return admin belonging to that tenant
            return await query.FirstOrDefaultAsync(
                a => a.TenantId == tenantId.Value && a.Email == email,
                ct
            );
        }

        // No tenant specified: return platform admin first (TenantId = null), then any match
        // Platform admin takes priority to preserve existing request-password-reset behaviour
        return await query
            .Where(a => a.Email == email)
            .OrderBy(a => a.TenantId == null ? 0 : 1)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<bool> UsernameExistsAsync(
        string username,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .AnyAsync(
                a => a.Username == username && (!excludeId.HasValue || a.Id != excludeId.Value),
                ct
            );
    }

    public async Task<Admin?> GetWithRolesAsync(Guid id, CancellationToken ct = default)
    {
        // ═══════════════════════════════════════════════════════════════
        // SINGLE-QUERY PROJECTION: Fetches ALL data in ONE Oracle round-trip.
        //
        // Previous 3-step approach did 3 queries × ~400ms = 1.2s.
        // This uses .Select() projection to generate a SINGLE SQL query.
        // EF Core translates the subqueries into JOINs/sub-SELECTs that
        // Oracle can optimize with index lookups.
        //
        // The projection bypasses IgnoreQueryFilters cascade issues because
        // .Where() inside .Select() generates explicit SQL WHERE clauses,
        // not global filter manipulations.
        //
        // USER GROUPS: Also loads roles inherited through active group
        // memberships, and group-level restrictions for merging.
        // ═══════════════════════════════════════════════════════════════

        var now = DateTime.UtcNow;

        var projection = await DbSet
            .IgnoreQueryFilters()
            .Where(a => a.Id == id)
            .Select(a => new
            {
                Admin = a,
                // Include Tenant for suspension checks in handlers
                Tenant = a.Tenant,
                // Entitlement intersection: load active tenant permissions for fail-closed effective permission calculation
                TenantPermissions = a.Tenant != null
                    ? a
                        .Tenant.TenantPermissions.Where(tp => !tp.IsDeleted && tp.IsActive)
                        .Select(tp => new
                        {
                            tp.Id,
                            tp.TenantId,
                            tp.PermissionId,
                            tp.IsActive,
                            tp.IsDeleted,
                        })
                        .ToList()
                    : null,
                // Mirrors ActiveAdminRoleSpec: IsActive + !IsDeleted + not expired
                // NOTE: Can't use Specification.ToExpression() inside .Select() —
                // EF Core requires inline lambdas for subquery translation.
                ActiveRoles = a
                    .AdminRoles.Where(ar =>
                        ar.IsActive
                        && !ar.IsDeleted
                        && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                    )
                    .Select(ar => new
                    {
                        AdminRole = ar,
                        Role = ar.Role,
                        Tenant = ar.Tenant,
                        Permissions = ar
                            .Role.RolePermissions.Where(rp => !rp.IsDeleted)
                            .Select(rp => new { RolePermission = rp, Permission = rp.Permission })
                            .ToList(),
                    })
                    .ToList(),

                // ─── User Group Roles ───────────────────────────────────
                // Load roles inherited through active group memberships.
                // These get merged into AdminRoles during re-assembly.
                GroupRoles = a
                    .AdminUserGroups.Where(aug =>
                        !aug.IsDeleted && aug.UserGroup.IsActive && !aug.UserGroup.IsDeleted
                    )
                    .SelectMany(aug => aug.UserGroup.UserGroupRoles.Where(ugr => !ugr.IsDeleted))
                    .Select(ugr => new
                    {
                        Role = ugr.Role,
                        Permissions = ugr
                            .Role.RolePermissions.Where(rp => !rp.IsDeleted)
                            .Select(rp => new { RolePermission = rp, Permission = rp.Permission })
                            .ToList(),
                    })
                    .ToList(),

                // ─── User Group Restrictions ────────────────────────────
                // Group-level field restrictions are additive (union) with role-level ones.
                GroupRestrictions = a
                    .AdminUserGroups.Where(aug =>
                        !aug.IsDeleted && aug.UserGroup.IsActive && !aug.UserGroup.IsDeleted
                    )
                    .SelectMany(aug => aug.UserGroup.UserGroupRestrictions.Where(r => !r.IsDeleted))
                    .Select(r => new { r.PermissionCode, r.RestrictedFieldsJson })
                    .ToList(),
            })
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);

        if (projection == null)
            return null;

        // Re-assemble the entity graph from the flat projection
        var admin = projection.Admin;
        admin.Tenant = projection.Tenant;
        if (admin.Tenant != null)
        {
            admin.Tenant.TenantPermissions =
                projection.TenantPermissions != null
                    ? projection
                        .TenantPermissions.Select(tp => new TenantPermission
                        {
                            Id = tp.Id,
                            TenantId = tp.TenantId,
                            PermissionId = tp.PermissionId,
                            IsActive = tp.IsActive,
                            IsDeleted = tp.IsDeleted,
                        })
                        .ToList()
                    : new List<TenantPermission>();
        }
        var adminRoles = new List<AdminRole>();

        // 1. Direct roles
        foreach (var roleData in projection.ActiveRoles)
        {
            var ar = roleData.AdminRole;
            ar.Role = roleData.Role;
            ar.Tenant = roleData.Tenant;
            ar.Role.RolePermissions = roleData
                .Permissions.Select(p =>
                {
                    var rp = p.RolePermission;
                    rp.Permission = p.Permission;
                    return rp;
                })
                .ToList();
            adminRoles.Add(ar);
        }

        // 2. Group-inherited roles — merge as synthetic AdminRole entries
        //    so ExtractTokenData sees a unified list.
        //    Only add roles not already directly assigned (avoid duplicates).
        var directRoleIds = adminRoles.Select(ar => ar.RoleId).ToHashSet();
        foreach (var groupRole in projection.GroupRoles)
        {
            if (directRoleIds.Contains(groupRole.Role.Id))
                continue; // Already has this role directly — skip

            directRoleIds.Add(groupRole.Role.Id);

            var syntheticAr = new AdminRole
            {
                Id = Guid.Empty, // Synthetic, not persisted
                AdminId = admin.Id,
                RoleId = groupRole.Role.Id,
                TenantId = admin.TenantId,
                IsActive = true,
                InheritToChildren = false,
                Role = groupRole.Role,
            };
            syntheticAr.Role.RolePermissions = groupRole
                .Permissions.Select(p =>
                {
                    var rp = p.RolePermission;
                    rp.Permission = p.Permission;
                    return rp;
                })
                .ToList();
            adminRoles.Add(syntheticAr);
        }

        admin.AdminRoles = adminRoles;

        // 3. Store group restrictions for merging in ExtractTokenData
        //    Using a tag-along pattern: attach as a simple list that
        //    AdminSecurityService can access.
        admin.GroupRestrictions = projection
            .GroupRestrictions.Select(r => (r.PermissionCode, r.RestrictedFieldsJson))
            .ToList();

        return admin;
    }

    public async Task<Admin?> GetByIdIgnoreFiltersAsync(Guid id, CancellationToken ct = default)
    {
        // Don't include roles, just get the Admin entity for VALIDATION.
        // Use AsNoTracking because we will update via ExecuteUpdateAsync, NOT via ChangeTracker.
        // This is CRITICAL: without AsNoTracking, modifying any property or collection
        // would cause SaveChanges to attempt an UPDATE, which fails due to Global Filters.
        return await AsQueryable()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<Admin?> GetByIdTrackedIgnoreFiltersAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await AsQueryableIgnoreFilters().FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<Admin?> GetByIdForAccountSetupAsync(Guid id, CancellationToken ct = default)
    {
        return await AsQueryableIgnoreFilters()
            .Include(a => a.Tenant)
            .FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<bool> ExistsIgnoreFiltersAsync(
        Guid id,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters().Where(a => a.Id == id && !a.IsDeleted);

        if (tenantId.HasValue)
        {
            query = query.Where(a => a.TenantId == tenantId.Value);
        }

        return await query.AnyAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetExistingIdsIgnoreFiltersAsync(
        IReadOnlyCollection<Guid> ids,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        if (ids.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        var query = AsNoTrackingIgnoreFilters().Where(a => ids.Contains(a.Id) && !a.IsDeleted);

        if (tenantId.HasValue)
        {
            query = query.Where(a => a.TenantId == tenantId.Value);
        }

        return await query.Select(a => a.Id).ToListAsync(ct);
    }

    public async Task<(IReadOnlyList<Admin> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool systemAdminsOnly = false,
        CancellationToken ct = default,
        IReadOnlyList<string>? emailSearchAliases = null
    )
    {
        var query = AsNoTrackingIgnoreFilters()
            .AsSplitQuery() // Prevent Cartesian explosion with multiple collection includes
            .Include(a => a.Tenant)
            .Include(a => a.AdminRoles)
                .ThenInclude(ar => ar.Role) // Needed for RoleNames in AdminListResponse
            .Include(a => a.AdminRoles)
                .ThenInclude(ar => ar.Tenant)
            .Include(a => a.AdminUserGroups)
                .ThenInclude(aug => aug.UserGroup) // Needed for GroupNames in AdminListResponse
            .AsQueryable();

        // If requesting system admins only (for super admin users)
        if (systemAdminsOnly)
        {
            // Return only admins who are super admins (IsSuperAdmin=true AND TenantId=null)
            query = query.Where(new SystemAdminSpec());
        }
        // Apply tenant filtering based on Admin.TenantId directly
        else if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
                return (Array.Empty<Admin>(), 0);

            query = query.Where(new AdminByTenantScopeSpec(accessibleTenantIds));
        }
        else
        {
            // System/Platform scope with no drill-down -> ONLY system admins (TenantId == null)
            query = query.Where(a => a.TenantId == null);
        }

        if (!string.IsNullOrEmpty(search))
            query = query.Where(new AdminSearchSpec(search, emailSearchAliases));

        if (isActive.HasValue)
            query = query.Where(new AdminStatusSpec(isActive.Value));

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<Admin?> GetLookupByIdAsync(
        Guid adminId,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters();

        if (accessibleTenantIds is null)
        {
            // Platform-wide scope may resolve only platform-owned admins.
            query = query.Where(admin => admin.TenantId == null);
        }
        else if (accessibleTenantIds.Count == 0)
        {
            return null;
        }
        else
        {
            // The exact registry-resolved tenant set replaces the narrower ambient home-tenant
            // filter, while AsNoTrackingIgnoreFilters restores the soft-delete predicate.
            query = query.Where(new AdminByTenantScopeSpec(accessibleTenantIds));
        }

        return await query.FirstOrDefaultAsync(admin => admin.Id == adminId, ct);
    }

    public async Task<IReadOnlyList<Admin>> GetLookupByNaturalKeysAsync(
        IReadOnlyList<string> naturalKeys,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    )
    {
        if (naturalKeys.Count == 0)
            return [];

        var lowered = naturalKeys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

        if (lowered.Count == 0)
            return [];

        var query = AsNoTrackingIgnoreFilters();
        if (accessibleTenantIds is null)
        {
            query = query.Where(admin => admin.TenantId == null);
        }
        else if (accessibleTenantIds.Count == 0)
        {
            return [];
        }
        else
        {
            query = query.Where(new AdminByTenantScopeSpec(accessibleTenantIds));
        }

        return await query
            .Where(admin =>
                lowered.Contains(admin.Email.ToLower())
                || lowered.Contains(admin.Username.ToLower())
            )
            .ToListAsync(ct);
    }

    public async Task<int> BulkUpdateStatusAsync(
        IEnumerable<Guid>? ids,
        bool isActive,
        bool protectTenantGuardians,
        string? search = null,
        bool? currentStatus = null,
        string? deactivationReason = null,
        string? deactivationReasonFilter = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = ApplyBulkMutationTenantScope(AsQueryable(), accessibleTenantIds)
            .Where(new NotDeletedSpec<Admin>());

        // If specific IDs provided, filter by them
        if (ids != null && ids.Any())
        {
            var idList = ids.ToList();
            query = query.Where(new ByIdsSpec<Admin>(idList));
        }
        else
        {
            // Apply search filter when using "Select All"
            if (!string.IsNullOrEmpty(search))
                query = query.Where(new AdminSearchSpec(search));

            // Apply current status filter
            if (currentStatus.HasValue)
                query = query.Where(new AdminStatusSpec(currentStatus.Value));
        }

        // H1: Filter by deactivation reason (e.g., only reactivate admins deactivated by subscription)
        if (!string.IsNullOrEmpty(deactivationReasonFilter))
            query = query.Where(a => a.DeactivationReason == deactivationReasonFilter);

        if (protectTenantGuardians && !isActive)
        {
            query = ApplyTenantGuardianProtection(query);
        }

        // H1: Set/clear DeactivationReason alongside IsActive
        return await query.ExecuteUpdateAsync(
            setters =>
                setters
                    .SetProperty(a => a.IsActive, isActive)
                    .SetProperty(a => a.DeactivationReason, isActive ? null : deactivationReason),
            ct
        );
    }

    public async Task<int> BulkDeleteAsync(
        IEnumerable<Guid>? ids,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = ApplyBulkMutationTenantScope(AsQueryable(), accessibleTenantIds)
            .Where(new NotDeletedSpec<Admin>());

        // If specific IDs provided, filter by them
        if (ids != null && ids.Any())
        {
            var idList = ids.ToList();
            query = query.Where(new ByIdsSpec<Admin>(idList));
        }
        else
        {
            // Apply search filter when using "Select All"
            if (!string.IsNullOrEmpty(search))
                query = query.Where(new AdminSearchSpec(search));

            // Apply status filter
            if (isActive.HasValue)
                query = query.Where(new AdminStatusSpec(isActive.Value));
        }

        query = ApplyTenantGuardianProtection(query);

        // Soft delete: Set IsDeleted = true
        return await query.ExecuteUpdateAsync(
            setters => setters.SetProperty(a => a.IsDeleted, true),
            ct
        );
    }

    /// <summary>
    /// Applies the permission's tenant scope to account-wide bulk mutations. Finite scopes
    /// replace ambient filters with a home-tenant fence and reject accounts with a non-deleted
    /// role assignment outside the scope, including global roles.
    /// </summary>
    internal IQueryable<Admin> ApplyBulkMutationTenantScope(
        IQueryable<Admin> query,
        IReadOnlyList<Guid>? accessibleTenantIds
    )
    {
        if (accessibleTenantIds is null)
        {
            return query;
        }

        var tenantIds = accessibleTenantIds.Distinct().ToArray();
        if (tenantIds.Length == 0)
        {
            return query.Where(_ => false);
        }

        query = query
            .IgnoreQueryFilters()
            .Where(admin =>
                !admin.IsDeleted
                && admin.TenantId.HasValue
                && tenantIds.Contains(admin.TenantId.Value)
            );

        var outOfScopeAdminIds = Context
            .Set<AdminRole>()
            .IgnoreQueryFilters()
            .Where(role =>
                !role.IsDeleted
                && (!role.TenantId.HasValue || !tenantIds.Contains(role.TenantId.Value))
            )
            .Select(role => role.AdminId);

        return query.Where(admin => !outOfScopeAdminIds.Contains(admin.Id));
    }

    /// <summary>Exclude protected and last tenant super-admin accounts from user bulk mutations.</summary>
    internal static IQueryable<Admin> ApplyTenantGuardianProtection(IQueryable<Admin> query)
    {
        return query.Where(admin => !admin.IsProtected && !admin.IsLastSuperAdminInTenant);
    }

    public async Task<int> BulkSoftDeleteByTenantIdsAsync(
        IEnumerable<Guid> tenantIds,
        Guid? deletedBy = null,
        CancellationToken ct = default
    )
    {
        var tenantIdList = tenantIds.ToList();
        if (tenantIdList.Count == 0)
            return 0;

        // Only set soft-delete flags. Guardian protection flags (IsProtected, etc.)
        // are preserved so they can be restored if the tenant is un-deleted.
        // The IdentitySoftDeleteCleanupJob.PreCleanupAsync() clears them
        // right before permanent deletion.
        return await AsQueryable()
            .Where(new NotDeletedSpec<Admin>().And(new AdminByTenantScopeSpec(tenantIdList)))
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(a => a.IsDeleted, true)
                        .SetProperty(a => a.DeletedAt, DateTime.UtcNow)
                        .SetProperty(a => a.DeletedBy, deletedBy),
                ct
            );
    }

    public async Task<int> TransferAdminsFromRoleToRoleAsync(
        Guid fromRoleId,
        Guid toRoleId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        // Get all admin role assignments for the source role
        var adminRoles = await context
            .AdminRoles.Where(new AdminRoleByRoleSpec(fromRoleId))
            .ToListAsync(ct);

        if (adminRoles.Count == 0)
            return 0;

        var transferred = 0;
        foreach (var adminRole in adminRoles)
        {
            // Check if admin already has the target role in same tenant
            var hasExisting = await context.AdminRoles.AnyAsync(
                ar =>
                    ar.AdminId == adminRole.AdminId
                    && ar.RoleId == toRoleId
                    && ar.TenantId == adminRole.TenantId,
                ct
            );

            if (!hasExisting)
            {
                // Create new role assignment
                context.AdminRoles.Add(
                    new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = adminRole.AdminId,
                        RoleId = toRoleId,
                        TenantId = adminRole.TenantId,
                    }
                );
                transferred++;
            }

            // Remove old assignment
            context.AdminRoles.Remove(adminRole);
        }

        await context.SaveChangesAsync(ct);
        return transferred;
    }

    public async Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId && !a.IsDeleted)
            .CountAsync(ct);
    }

    public async Task<int> CountSystemAdminsAsync(CancellationToken ct = default)
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(new SystemAdminSpec())
            .CountAsync(ct);
    }

    public async Task<int> RemoveAllRolesAsync(Guid adminId, CancellationToken ct = default)
    {
        var context = (IdentityDbContext)Context;

        // Use ExecuteDeleteAsync for a direct database delete, bypassing change tracker.
        // IgnoreQueryFilters ensures we delete roles even if they belong to a different tenant (for System Admins transfer).
        return await context
            .AdminRoles.IgnoreQueryFilters()
            .Where(new AdminRoleByAdminSpec(adminId))
            .ExecuteDeleteAsync(ct);
    }

    public async Task<int> UpdateDirectAsync(
        Guid adminId,
        Guid? newTenantId,
        bool isSuperAdmin,
        string newUsername,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new ByIdSpec<Admin>(adminId))
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(a => a.TenantId, newTenantId)
                        .SetProperty(a => a.IsSuperAdmin, isSuperAdmin)
                        .SetProperty(a => a.Username, newUsername)
                        .SetProperty(a => a.ModifiedAt, DateTime.UtcNow),
                ct
            );
    }

    public async Task AddRoleDirectAsync(
        Guid adminId,
        Guid roleId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        // Insert AdminRole directly to DbSet, NOT through Admin.AdminRoles navigation property.
        // This avoids any ChangeTracker interaction with the Admin entity.
        var adminRole = new AdminRole
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            RoleId = roleId,
            TenantId = tenantId, // CRITICAL: Set the correct TenantId for the new role!
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
            InheritToChildren = true,
        };

        context.AdminRoles.Add(adminRole);
        await context.SaveChangesAsync(ct);
    }

    public async Task AddRolesDirectAsync(
        IEnumerable<AdminRole> roles,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        // Bulk insert AdminRoles directly to DbSet, bypassing navigation properties.
        await context.AdminRoles.AddRangeAsync(roles, ct);
        await context.SaveChangesAsync(ct);
    }

    public async Task<int> RemoveRolesByScopeAsync(
        Guid adminId,
        Guid? scopeTenantId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        var query = context
            .AdminRoles.IgnoreQueryFilters()
            .Where(new AdminRoleByAdminSpec(adminId));

        // Scope Logic:
        // If scopeTenantId is provided (Guid), delete roles for that Tenant.
        // If scopeTenantId is NULL (Global), delete roles where TenantId IS NULL.
        // This ensures rigorous separation of concerns.
        if (scopeTenantId.HasValue)
        {
            query = query.Where(ar => ar.TenantId == scopeTenantId.Value);
        }
        else
        {
            query = query.Where(ar => ar.TenantId == null);
        }

        return await query.ExecuteDeleteAsync(ct);
    }

    public async Task<IReadOnlyList<Admin>> SearchByUsernameAsync(
        string query,
        int maxResults = 10,
        CancellationToken ct = default
    )
    {
        var spec = new AdminStatusSpec(true).And(new AdminSearchSpec(query));
        var scoped = AsNoTracking().Where(spec);

        // Explicit tenant predicate — the global filter is NOT sufficient here. It resolves to
        // "TenantId == null || TenantId == CurrentTenantId", and its null branch is exactly the
        // platform super-admin predicate, so relying on it alone lets any tenant admin enumerate
        // platform accounts through the recipient / notification-target autocomplete.
        if (_currentUser.TenantId.HasValue)
        {
            var tenantId = _currentUser.TenantId.Value;
            scoped = scoped.Where(a => a.TenantId == tenantId);
        }
        else
        {
            // Platform scope (no tenant claim, no drill-down context): platform admins only.
            scoped = scoped.Where(a => a.TenantId == null);
        }

        return await scoped.OrderBy(a => a.Username).Take(maxResults).ToListAsync(ct);
    }

    /// <summary>
    /// Lightweight count — NO Include(), NO entity loading, just SELECT COUNT(*).
    /// </summary>
    public async Task<int> CountAsync(
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool systemAdminsOnly = false,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters(); // NO Include()!

        if (systemAdminsOnly)
        {
            query = query.Where(new SystemAdminSpec());
        }
        else if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
                return 0;
            query = query.Where(new AdminByTenantScopeSpec(accessibleTenantIds));
        }
        else
        {
            // System/Platform scope with no drill-down -> ONLY system admins (TenantId == null)
            query = query.Where(a => a.TenantId == null);
        }

        if (isActive.HasValue)
            query = query.Where(new AdminStatusSpec(isActive.Value));

        return await query.CountAsync(ct);
    }

    /// <summary>
    /// Lightweight role ID fetch — NO entity graph loading, just SELECT RoleId.
    /// </summary>
    public async Task<List<Guid>> GetRoleIdsForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        return await context
            .AdminRoles.AsNoTracking()
            .Where(ar => ar.AdminId == adminId && !ar.IsDeleted)
            .Select(ar => ar.RoleId)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Gets the single protected admin for a specific tenant scope (null = System).
    /// Assumes there is only exactly one protected admin per tenant.
    /// </summary>
    public async Task<Admin?> GetProtectedAdminAsync(Guid? tenantId, CancellationToken ct = default)
    {
        return await AsQueryable()
            .FirstOrDefaultAsync(a => a.TenantId == tenantId && a.IsProtected, ct);
    }

    public async Task<Admin?> GetBySetupTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
        // Use IgnoreQueryFilters to find admins in any tenant scope.
        // Include Tenant for display purposes on the setup page.
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted && a.AccountSetupTokenHash == tokenHash)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<Admin?> GetByMagicLinkTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
        // IgnoreQueryFilters so the lookup works across all tenant scopes.
        // Include Tenant for suspension checks in the command handler.
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted && a.MagicLinkTokenHash == tokenHash)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Returns ALL admin records that share the given magic-link token hash and
    /// have not yet expired. Used by the verify handler for multi-workspace support:
    /// one token is stored on every admin record for the email, so we retrieve all
    /// of them and either issue JWT directly (1 result) or show workspace picker (N).
    /// Includes Tenant + Settings navigation for workspace picker cards.
    /// </summary>
    public async Task<IReadOnlyList<Admin>> GetAllByMagicLinkTokenHashAsync(
        string tokenHash,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
                .ThenInclude(t => t!.Settings)
            .Where(a =>
                !a.IsDeleted
                && a.MagicLinkTokenHash == tokenHash
                && a.MagicLinkTokenExpiry != null
                && a.MagicLinkTokenExpiry > now
            )
            .OrderBy(a => a.TenantId == null ? 0 : 1)
            .ThenBy(a => a.Tenant != null ? a.Tenant.Name : "")
            .ToListAsync(ct);
    }

    /// <summary>
    /// Finds ALL admin accounts for a given email across ALL tenants.
    /// Used by the workspace discovery flow to show users which organizations they belong to.
    /// Returns only active, non-deleted admins (including non-activated ones — shown as "setup pending").
    /// </summary>
    public async Task<IReadOnlyList<Admin>> FindByEmailAcrossTenantsAsync(
        string email,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .IgnoreQueryFilters() // Bypass TenantId global filter to search globally
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted && a.Email == email)
            .OrderBy(a => a.TenantId == null ? 0 : 1) // Platform admins first
            .ThenBy(a => a.Tenant != null ? a.Tenant.Name : "")
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<Admin?> GetByEmailForPasswordResetAsync(
        string email,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var query = AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted && a.Email == email);

        if (tenantId.HasValue)
        {
            return await query.FirstOrDefaultAsync(a => a.TenantId == tenantId.Value, ct);
        }

        // No tenant specified: platform admin first, then any match
        return await query.OrderBy(a => a.TenantId == null ? 0 : 1).FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<Admin>> GetAllByEmailForPasswordResetAsync(
        string email,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Include(a => a.Tenant)
            .Where(a => !a.IsDeleted && a.Email == email)
            .OrderBy(a => a.TenantId == null ? 0 : 1)
            .ThenBy(a => a.Tenant != null ? a.Tenant.Name : "")
            .ToListAsync(ct); // No AsNoTracking — tracked so modifications can be saved
    }

    /// <summary>
    /// Directly updates MagicLinkTokenHash and MagicLinkTokenExpiry for a set of admin IDs
    /// via a single SQL UPDATE, bypassing EF change tracking.
    /// Used by RequestMagicLinkLoginCommandHandler because FindByEmailAcrossTenantsAsync
    /// returns AsNoTracking entities — modifying them and calling SaveChanges silently does nothing.
    /// </summary>
    public async Task UpdateMagicLinkTokenAsync(
        IReadOnlyList<Guid> adminIds,
        string tokenHash,
        DateTime expiry,
        CancellationToken ct = default
    )
    {
        await AsQueryable()
            .IgnoreQueryFilters()
            .Where(a => adminIds.Contains(a.Id))
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(a => a.MagicLinkTokenHash, tokenHash)
                        .SetProperty(a => a.MagicLinkTokenExpiry, expiry),
                ct
            );
    }

    /// <summary>
    /// Returns ALL admin records matching the given email across ALL tenants (platform + all tenants).
    /// Used by the credentials-first multi-workspace login flow:
    ///   1. Validate credentials
    ///   2. If only 1 match → issue JWT for that tenant
    ///   3. If multiple → return workspace list for user to choose
    /// Ordered: platform admin first, then by tenant name.
    /// </summary>
    public async Task<IReadOnlyList<Admin>> GetAllByEmailForLoginDiscoveryAsync(
        string email,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .IgnoreQueryFilters() // Cross-tenant lookup — bypass global TenantId filter
            .Include(a => a.Tenant)
                .ThenInclude(t => t!.Settings)
            .Where(a => !a.IsDeleted && a.Email == email)
            .OrderBy(a => a.TenantId == null ? 0 : 1) // Platform admin first
            .ThenBy(a => a.Tenant != null ? a.Tenant.Name : "")
            .ToListAsync(ct);
    }

    /// <summary>
    /// Gets active admin role assignments that expire within the requested UTC window.
    /// </summary>
    public async Task<IReadOnlyList<ExpiringAdminRoleProjection>> GetExpiringRoleAssignmentsAsync(
        IReadOnlyList<Guid>? accessibleTenantIds,
        int withinDays,
        CancellationToken ct = default
    )
    {
        if (accessibleTenantIds is { Count: 0 })
            return Array.Empty<ExpiringAdminRoleProjection>();

        var context = (IdentityDbContext)Context;
        var now = DateTime.UtcNow;
        var cutoff = now.AddDays(Math.Max(0, withinDays));

        var query = context
            .AdminRoles.AsNoTracking()
            .Where(ar =>
                ar.IsActive
                && !ar.IsDeleted
                && ar.ExpiresAt.HasValue
                && ar.ExpiresAt.Value >= now
                && ar.ExpiresAt.Value <= cutoff
                && ar.Admin.IsActive
                && !ar.Admin.IsDeleted
                && ar.Role.IsActive
                && !ar.Role.IsDeleted
            );

        if (accessibleTenantIds != null)
        {
            query = query.Where(ar =>
                ar.TenantId.HasValue && accessibleTenantIds.Contains(ar.TenantId.Value)
            );
        }

        return await query
            .OrderBy(ar => ar.ExpiresAt)
            .ThenBy(ar => ar.Admin.Username)
            .Select(ar => new ExpiringAdminRoleProjection(
                ar.Admin.Username,
                ar.Role.NameEn,
                ar.ExpiresAt!.Value,
                ar.Tenant != null ? ar.Tenant.Name : null
            ))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Find ALL admin records matching an identifier (email, username, or phone)
    /// across ALL tenants. Used for phone OTP and other passwordless sign-in flows
    /// when no tenantId is specified, to discover which workspaces the identifier belongs to.
    /// Returns active, non-deleted admins (including non-activated ones shown as "setup pending").
    /// </summary>
    public async Task<IReadOnlyList<Admin>> FindByIdentifierAcrossTenantsAsync(
        string identifier,
        CancellationToken ct = default
    )
    {
        var normalized = identifier.Trim().ToLowerInvariant();
        return await AsQueryable()
            .IgnoreQueryFilters() // Bypass TenantId global filter
            .Include(a => a.Tenant)
                .ThenInclude(t => t!.Settings)
            .Where(a =>
                !a.IsDeleted
                && a.IsActive
                && (
                    a.Email.ToLower() == normalized
                    || a.Username.ToLower() == normalized
                    || (a.PhoneNumber != null && a.PhoneNumber == identifier.Trim())
                )
            )
            .OrderBy(a => a.TenantId == null ? 0 : 1) // Platform admin first
            .ThenBy(a => a.Tenant != null ? a.Tenant.Name : "")
            .AsNoTracking()
            .ToListAsync(ct);
    }
}
