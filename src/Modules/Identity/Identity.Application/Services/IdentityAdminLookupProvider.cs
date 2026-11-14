using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Search;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Makes Identity admins selectable from another module's picker, and resolvable by id so a
/// stored <c>EntityReference</c> to an admin can render a name.
///
/// Reads through <see cref="IAdminRepository.GetPagedAsync"/> and
/// <see cref="Core.Domain.Abstractions.IReadRepository{TEntity,TId}.GetByIdAsync"/> — the identical
/// calls <c>GetAdminsQueryHandler</c> and the admin detail screen make. Nothing here reaches around the
/// repository, and nothing here checks permissions: <see cref="IEntityLookupRegistry"/> has already
/// required <c>admins.view</c>, and resolved that permission's effective scope, before dispatching.
///
/// <para>
/// WHY A SEPARATE CLASS FROM <see cref="IdentityUserLookupProvider"/> rather than a second entry in
/// its <c>HandledKeys</c>. The two entities are not the same shape where it matters. <c>Admin</c> has
/// a NULLABLE <c>TenantId</c> and <c>User</c> does not, so the platform-row question is live here and
/// vacuous there; the repositories differ in whether they honour the ambient query filters (see the
/// next paragraph, which has no equivalent on the user side); and the two projections derive
/// <c>IsActive</c> from different columns. A single class covering both would carry a doc comment that
/// has to say "except when the key is the other one" four times.
/// </para>
///
/// <para>
/// THE ONE THING ABOUT THIS PROVIDER THAT IS NOT TRUE OF THE OTHER FIVE:
/// <see cref="IAdminRepository.GetPagedAsync"/> reads through <c>AsNoTrackingIgnoreFilters()</c>, so
/// the AMBIENT TENANT FILTER DOES NOT APPLY on the paged path. It keeps the soft-delete predicate
/// (<c>IgnoreQueryFilters().Where(e =&gt; !e.IsDeleted)</c>) but deliberately drops the tenant one,
/// because the admin list screen has to be able to serve a platform operator every tenant's admins and
/// gets its tenancy from the <c>accessibleTenantIds</c> argument instead — which
/// <c>GetAdminsQueryHandler</c> fills from <see cref="IDataScopeService"/> for <c>admins.view</c>.
/// </para>
///
/// <para>
/// So this provider MUST push <see cref="EntityLookupScope.TenantIds"/> down: it is not merely the
/// accuracy optimisation it is for <see cref="IdentityUserLookupProvider"/>, it is the only tenant
/// predicate the paged query has. Passing null where a tenant list belongs would hand the SQL every
/// admin in every tenant. That would still not LEAK — every row carries its real <c>TenantId</c> and
/// <see cref="IEntityLookupProvider.EnforcesScopeInSearchQuery"/> is enabled only because this
/// repository receives the resolved tenant ids before counting and paging. The registry also rejects
/// an out-of-scope returned row as defense in depth, but that post-query check cannot repair an
/// over-broad aggregate count.
/// </para>
///
/// <para>
/// <c>systemAdminsOnly</c> IS PASSED false, EXPLICITLY. Passing true does not narrow the result the way
/// the name suggests — <c>SystemAdminSpec</c> is <c>IsSuperAdmin &amp;&amp; TenantId == null</c>, and it
/// REPLACES the tenant-scope branch rather than intersecting with it (see the <c>if/else if</c> in
/// <see cref="IAdminRepository.GetPagedAsync"/>'s implementation). A provider that passed true would
/// therefore return exactly the platform super admins and nothing else, with no tenant predicate at
/// all: the one set of rows that must never reach a tenant caller, selected on purpose. The registry
/// would still drop every one of them, so the visible symptom would be a permanently empty picker —
/// which is why this is stated here rather than left as a default.
/// </para>
///
/// <para>
/// WHAT A ROW MAY CARRY, AND WHAT IT MAY NOT. An admin record is the most sensitive thing this seam
/// points at, so the projection is narrower than the two person providers', not merely as narrow.
/// <c>DisplayName</c> is the admin's name, falling back to their username; <c>Secondary</c> is the
/// username; and that is all.
/// </para>
///
/// <list type="bullet">
///   <item><b>The username IS carried</b>, for the same reason
///         <see cref="IdentityUserLookupProvider"/> carries it: an operator has to be able to tell two
///         people called Ahmed apart, and the username does that while being the identifier that
///         person already sees on their own login screen. It is also not a new disclosure — this
///         product already ships an admin autocomplete keyed on exactly this field
///         (<c>IAdminRepository.SearchByUsernameAsync</c>, behind
///         <c>SearchNotificationTargetsQuery</c> and <c>SearchRecipientsQuery</c>), and that one
///         checks no permission in its handler at all, where this path requires <c>admins.view</c>
///         and that permission's resolved scope.</item>
///   <item><b>Not the email address or the phone number.</b> Contactable PII, and the picker works
///         without either — the same trade <see cref="IdentityUserLookupProvider"/> makes and
///         <c>HrmsStaffLookupProvider</c> makes.</item>
///   <item><b>Not the role names, and not <c>IsSuperAdmin</c>.</b> This is the exclusion specific to
///         admins and the one worth the most care. <c>AdminListResponse</c> carries both, because the
///         admin list SCREEN is where you go to manage roles. In a dropdown they would answer a
///         different question — "which of these accounts is worth attacking" — for anyone holding
///         nothing more than <c>admins.view</c>, and neither is needed to disambiguate two names.
///         Publishing "this one is the tenant super admin" next to a username is reconnaissance, and a
///         picker is exactly the surface that would emit it a hundred rows at a time.</item>
///   <item><b>Not the tenant's name.</b> A tenant caller already knows which tenant they are in, and
///         for a platform caller it would put other tenants' names in a dropdown. There is no field
///         for it on <see cref="EntityLookupItem"/> precisely so that this does not become an
///         available shortcut.</item>
/// </list>
///
/// <para>
/// AND WHAT <c>IsActive</c> IS DERIVED FROM. <c>Admin.IsActive</c>, the flag the module's own
/// <c>AdminStatusSpec</c> filters on and <c>AdminListResponse.IsActive</c> renders — so the picker's
/// greyed-out rows and the screen's disabled rows are the same rows. Deliberately NOT combined with
/// <c>IsAccountActivated</c> or <c>LockoutEnd</c>, even though both are readable here: the first
/// distinguishes an admin who still has a pending account-setup token, and the second an account
/// currently locked out by failed logins. Both are states an attacker would like to be able to
/// enumerate, and neither is needed in order to grey out a row.
/// </para>
/// </summary>
public sealed class IdentityAdminLookupProvider(
    IAdminRepository admins,
    IRestrictedFieldsResolver restrictedFields
) : IEntityLookupProvider
{
    public const string AdminKey = "identity.admin";

    public IReadOnlyList<string> HandledKeys { get; } = [AdminKey];
    public bool EnforcesScopeInSearchQuery => true;
    public bool EnforcesFieldVisibilityForResolution => true;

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
            // Unreachable through the registry, which resolves by HandledKeys. Guarded so a future
            // second key added to HandledKeys without a branch here fails closed rather than returning
            // admins under some other entity type's name.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        // accessibleTenantIds is the ONLY tenant predicate on this query -- see the class comment for
        // why, and why passing null here for a tenant caller would be a correctness bug rather than a
        // leak. It is the same argument GetAdminsQueryHandler fills from IDataScopeService for the same
        // permission, so the picker and the admins list screen agree about which tenants' rows exist.
        //
        // isActive stays null for the same reason it does on the users provider: a deactivated admin is
        // still a valid thing to have been referenced by, and filtering them out would make an existing
        // reference unresolvable rather than merely dormant. IsActive on the projection carries that.
        //
        // systemAdminsOnly: false, explicitly rather than by default -- see the class comment for what
        // true actually does, which is not what its name suggests.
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

    /// <summary>
    /// The by-id companion to <see cref="SearchAsync"/>, so a stored reference renders the same label
    /// the user picked it by.
    ///
    /// <para>
    /// Reads through the base <c>IReadRepository.GetByIdAsync</c>, which -- unlike the paged path above
    /// -- goes through the plain <c>DbSet</c> and therefore DOES carry the ambient tenant filter as
    /// well as the soft-delete predicate. The two paths thus reach the same row set by different
    /// routes: the paged one because the scope was pushed into SQL, this one because the ambient filter
    /// caps it and the registry re-checks the row. Both end at the same answer, which is the property
    /// that matters -- an admin the picker refuses to offer must not become nameable just because
    /// someone holds their id.
    /// </para>
    ///
    /// <para>
    /// The one row the ambient filter admits and the scope must reject is the platform-owned admin:
    /// that filter is <c>TenantId == null || TenantId == CurrentTenantId</c>, so a platform admin comes
    /// back from here to every tenant caller. <see cref="IEntityLookupRegistry.ResolveAsync"/> collapses
    /// it into the same NotFound a deleted row produces, which is what stops this path being the
    /// quieter way to name a record the picker would not have offered. Asserted end to end in the
    /// tests, through the real registry, rather than assumed from the seam's contract.
    /// </para>
    /// </summary>
    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFields.GetRestrictedFieldsAsync("admins", ct);
        if (restricted.Overlaps(AdminProjectionFields))
        {
            return null;
        }

        if (!string.Equals(entityTypeKey, AdminKey, StringComparison.OrdinalIgnoreCase))
        {
            // Same fail-closed guard as SearchAsync's, for the same reason.
            return null;
        }

        var admin = await admins.GetLookupByIdAsync(entityId, scope.TenantIds, ct);

        // Resolution uses the exact registry scope and soft-delete predicate, matching the paged path
        // even when authorized hierarchy tenants extend beyond the ambient home-tenant filter.
        return admin is null ? null : Project(admin);
    }

    public async Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        string entityTypeKey,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var result = new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
        if (
            !string.Equals(entityTypeKey, AdminKey, StringComparison.OrdinalIgnoreCase)
            || naturalKeys.Count == 0
        )
        {
            return result;
        }

        var restricted = await restrictedFields.GetRestrictedFieldsAsync("admins", ct);
        if (restricted.Overlaps(AdminSearchOrProjectionFields))
        {
            return result;
        }

        var cleanKeys = naturalKeys
            .Where(k =>
                !string.IsNullOrWhiteSpace(k)
                && !Core.Application.DataExchange.SpreadsheetValueNormalizer.LooksLikeRawGuid(k)
            )
            .Select(k => k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(200)
            .ToList();

        if (cleanKeys.Count == 0)
        {
            return result;
        }

        var matches = await admins.GetLookupByNaturalKeysAsync(cleanKeys, scope.TenantIds, ct);
        foreach (var key in cleanKeys)
        {
            var found = matches.FirstOrDefault(a =>
                string.Equals(a.Email, key, StringComparison.OrdinalIgnoreCase)
                || string.Equals(a.Username, key, StringComparison.OrdinalIgnoreCase)
            );
            if (found is not null)
            {
                result[key] = Project(found);
            }
        }

        return result;
    }

    /// <summary>
    /// One projection, shared by both paths, carrying the row's own <c>TenantId</c> so the registry can
    /// apply the caller's scope to it. A second projection written inline on the by-id path would be
    /// free to drift wider than the picker's -- and on an admin the direction it drifts is toward roles
    /// and super-admin status, because a single-row read always looks like it can afford one more field
    /// -- or to forget the tenant id, which would make every row of that path invisible to a tenant
    /// caller.
    /// </summary>
    private static EntityLookupRow Project(Domain.Entities.Admin admin) =>
        new(
            new EntityLookupItem(
                admin.Id,
                BuildDisplayName(admin.FirstName, admin.LastName, admin.Username, admin.Id),
                // The username, and nothing else. Not Email, not PhoneNumber, not the role names, not
                // IsSuperAdmin -- see the class comment for why each of those is refused rather than
                // omitted for lack of space.
                admin.Username,
                // Admin.IsActive, not a combination of it with IsAccountActivated and LockoutEnd. The
                // class comment explains what those two would additionally publish.
                IsActive: admin.IsActive
            ),
            // Nullable on Admin -- a platform super admin has no tenant -- so this is the value the
            // registry's platform-row exclusion actually turns on. Reported exactly as stored; nothing
            // here substitutes the caller's own tenant for a missing one, which is the only way a row
            // could be smuggled past EntityLookupScope.Permits.
            admin.TenantId
        );

    private static readonly HashSet<string> AdminProjectionFields = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        nameof(Domain.Entities.Admin.FirstName),
        nameof(Domain.Entities.Admin.LastName),
        nameof(Domain.Entities.Admin.Username),
        nameof(Domain.Entities.Admin.IsActive),
    };

    private static readonly HashSet<string> AdminSearchOrProjectionFields = new(
        AdminProjectionFields,
        StringComparer.OrdinalIgnoreCase
    )
    {
        nameof(Domain.Entities.Admin.Email),
    };

    /// <summary>
    /// Never returns blank. Falls back through the username before the id, like
    /// <see cref="IdentityUserLookupProvider"/> and unlike the staff/party providers: an admin always
    /// HAS a username -- it is <c>[Required]</c> and is what they log in with -- so it is a strictly
    /// better last resort than a raw Guid, and reaching the id at all would mean the row is malformed.
    /// A textless row could not be searched for, reported, or told apart from another textless row.
    /// </summary>
    private static string BuildDisplayName(string? first, string? last, string? username, Guid id)
    {
        var name = $"{first} {last}".Trim();
        if (name.Length > 0)
        {
            return name;
        }

        return string.IsNullOrWhiteSpace(username) ? id.ToString() : username;
    }
}
