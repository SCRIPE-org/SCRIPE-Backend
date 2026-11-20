using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Search;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Makes Identity admins selectable from another module's picker, and resolvable by id so a
/// stored <c>EntityReference</c> to an admin can render a name.
///
/// <para>
/// Reads through <see cref="IAdminRepository.GetPagedAsync"/> and
/// <see cref="IAdminRepository.GetLookupByIdAsync"/> — matching the Identity admin list and detail
/// screens while delegating permission and scope enforcement to <see cref="IEntityLookupRegistry"/>.
/// </para>
///
/// <para>
/// Unlike user lookups, <c>Admin.TenantId</c> is nullable (platform super admins) and
/// <c>GetPagedAsync</c> drops the ambient tenant filter, so <see cref="EntityLookupScope.TenantIds"/>
/// MUST be pushed down explicitly and <c>systemAdminsOnly</c> MUST remain <c>false</c>.
/// Projected rows carry only <c>DisplayName</c> (falling back to username), <c>Secondary</c>
/// (username), and <c>Admin.IsActive</c> — intentionally excluding email, phone, roles, super-admin
/// status, tenant name, activation status, and lockout status.
/// </para>
/// </summary>
public sealed partial class IdentityAdminLookupProvider(
    IAdminRepository admins,
    IRestrictedFieldsResolver restrictedFields
) : IEntityLookupProvider
{
    /// <summary>
    /// Registry entity type key handled by this lookup provider.
    /// </summary>
    public const string AdminKey = "identity.admin";

    /// <summary>
    /// Gets the entity type keys handled by this provider.
    /// </summary>
    public IReadOnlyList<string> HandledKeys { get; } = [AdminKey];

    /// <summary>
    /// Gets a value indicating whether search queries enforce <see cref="EntityLookupScope.TenantIds"/> at the repository layer.
    /// </summary>
    public bool EnforcesScopeInSearchQuery => true;

    /// <summary>
    /// Gets a value indicating whether single-entity and batch resolution check field-level visibility restrictions.
    /// </summary>
    public bool EnforcesFieldVisibilityForResolution => true;

    /// <summary>
    /// Searches non-deleted admins within the caller's authorized tenant scope, subject to field-level restrictions.
    /// </summary>
    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFields.GetRestrictedFieldsAsync("admins", ct);
        if (restricted.Overlaps(AdminSearchOrProjectionFields))
        {
            // Admin search also matches Email, even though Email is intentionally not projected.
            // A protected predicate field must not influence candidates or TotalCount.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        if (!string.Equals(request.EntityTypeKey, AdminKey, StringComparison.OrdinalIgnoreCase))
        {
            // Guarded fail-closed branch in case HandledKeys expands in the future.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        IReadOnlyList<string>? emailSearchAliases = null;
        if (ContactSearchNormalizer.TryNormalizeEmail(request.Search, out var normalizedEmail))
        {
            emailSearchAliases = string.Equals(
                normalizedEmail.SearchKey,
                normalizedEmail.UnicodeSearchKey,
                StringComparison.OrdinalIgnoreCase
            )
                ? [normalizedEmail.SearchKey]
                : [normalizedEmail.SearchKey, normalizedEmail.UnicodeSearchKey];
        }

        var (items, totalCount) = await admins.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            isActive: null,
            accessibleTenantIds: scope.TenantIds,
            systemAdminsOnly: false,
            ct,
            emailSearchAliases
        );

        var projected = items.Select(Project).ToList();

        return new PagedResult<EntityLookupRow>(
            projected,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
