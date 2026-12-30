using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Search;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Makes Identity users selectable from another module's picker, and resolvable by id so a
/// stored <c>EntityReference</c> to a user can render a name.
///
/// <para>
/// Reads through <see cref="IUserRepository.GetPagedAsync"/> and
/// <see cref="IUserRepository.GetLookupByIdAsync"/> — matching the Identity user list and detail
/// screens while delegating permission and scope enforcement to <see cref="IEntityLookupRegistry"/>.
/// </para>
///
/// <para>
/// Unlike user lookups, <c>User.TenantId</c> is nullable (platform super users) and
/// <c>GetPagedAsync</c> drops the ambient tenant filter, so <see cref="EntityLookupScope.TenantIds"/>
/// MUST be pushed down explicitly and <c>systemUsersOnly</c> MUST remain <c>false</c>.
/// Projected rows carry only <c>DisplayName</c> (falling back to username), <c>Secondary</c>
/// (username), and <c>User.IsActive</c> — intentionally excluding email, phone, roles, super-user
/// status, tenant name, activation status, and lockout status.
/// </para>
/// </summary>
public sealed partial class IdentityUserLookupProvider(
    IUserRepository users,
    IRestrictedFieldsResolver restrictedFields
) : IEntityLookupProvider
{
    /// <summary>
    /// Registry entity type key handled by this lookup provider.
    /// </summary>
    public const string UserKey = "identity.user";

    /// <summary>
    /// Gets the entity type keys handled by this provider.
    /// </summary>
    public IReadOnlyList<string> HandledKeys { get; } = [UserKey];

    /// <summary>
    /// Gets a value indicating whether search queries enforce <see cref="EntityLookupScope.TenantIds"/> at the repository layer.
    /// </summary>
    public bool EnforcesScopeInSearchQuery => true;

    /// <summary>
    /// Gets a value indicating whether single-entity and batch resolution check field-level visibility restrictions.
    /// </summary>
    public bool EnforcesFieldVisibilityForResolution => true;

    /// <summary>
    /// Searches non-deleted users within the caller's authorized tenant scope, subject to field-level restrictions.
    /// </summary>
    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFields.GetRestrictedFieldsAsync("users", ct);
        if (restricted.Overlaps(UserSearchOrProjectionFields))
        {
            // User search also matches Email, even though Email is intentionally not projected.
            // A protected predicate field must not influence candidates or TotalCount.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        if (!string.Equals(request.EntityTypeKey, UserKey, StringComparison.OrdinalIgnoreCase))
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

        var (items, totalCount) = await users.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            isActive: null,
            accessibleTenantIds: scope.TenantIds,
            systemUsersOnly: false,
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
