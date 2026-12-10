using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Search;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Services;

/// <summary>
/// Makes Hrms staff members selectable from another module's picker.
///
/// Reads through <see cref="IStaffMemberRepository.GetPagedAsync"/> — the identical call
/// <c>GetStaffMembersQueryHandler</c> makes for the staff list screen. That is the point: the picker
/// and the screen run the same query against the same tenant-filtered, soft-delete-filtered DbSet,
/// so they cannot disagree about which rows exist. Nothing here reaches around the repository, and
/// nothing here checks permissions — <see cref="IEntityLookupRegistry"/> has already required
/// <c>staff-members.view</c> before dispatching.
///
/// <para>
/// The resolved tenant scope is pushed into <see cref="IStaffMemberRepository.GetLookupPagedAsync"/>
/// before search, count, sort and pagination. The module's own list API keeps its existing repository
/// method; the lookup path uses a separate scope-aware repository method so page totals are computed
/// only over authorized rows. The registry rechecks returned rows as defense in depth.
/// </para>
///
/// Only <c>hrms.staff-member</c> is handled. The other six Hrms entity types in
/// <see cref="Core.Application.CoreEntityTypeCatalog"/> have no picker asking for them yet, and a
/// provider that claimed a key it could not actually project would be worse than one that declines
/// it: the registry would stop reporting the dependency as unavailable.
/// </summary>
public sealed partial class HrmsStaffLookupProvider(
    IStaffMemberRepository staffMembers,
    IRestrictedFieldsResolver restrictedFields,
    ICurrentUser? currentUser = null,
    IOperationalScopeAccessResolver? scopeResolver = null
) : IEntityLookupProvider
{
    public const string StaffMemberKey = "hrms.staff-member";

    public IReadOnlyList<string> HandledKeys { get; } = [StaffMemberKey];
    public bool EnforcesScopeInSearchQuery => true;
    public bool EnforcesFieldVisibilityForResolution => true;

    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (currentUser is null || scopeResolver is null)
        {
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        var restricted = await restrictedFields.GetRestrictedFieldsAsync("staff-members", ct);
        if (
            restricted.Overlaps(StaffSearchFields)
            || restricted.Contains(nameof(StaffMember.IsActive))
        )
        {
            // First/last name and Email participate in the repository search predicate. IsActive is
            // part of the fixed lookup DTO, so those restrictions fail closed before count or page.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        if (
            !string.Equals(
                request.EntityTypeKey,
                StaffMemberKey,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            // Unreachable through the registry, which resolves by HandledKeys. Guarded anyway so a
            // future second key added to HandledKeys without a branch here fails closed instead of
            // silently returning staff members under the wrong key.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        // Sort explicitly rather than relying on the repository's default: an unstable order makes
        // page 2 of a picker repeat rows the caller already saw on page 1.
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

        var (items, totalCount) = await ExecuteScopedLookupSearchAsync(
            request,
            scope,
            emailSearchAliases,
            ct
        );

        var includeJobTitle = !restricted.Contains(nameof(StaffMember.JobTitle));
        var projected = items.Select(staff => Project(staff, includeJobTitle)).ToList();

        return new PagedResult<EntityLookupRow>(
            projected,
            totalCount,
            request.Page,
            request.PageSize
        );
    }

    /// <summary>
    /// The by-id companion to <see cref="SearchAsync"/>, added so a stored reference can render the
    /// same label the user picked it by.
    ///
    /// <para>
    /// Reads through the owning repository with the exact registry-authorized tenant set. The
    /// repository restores the soft-delete predicate after bypassing a narrower ambient home-tenant
    /// filter, so authorized hierarchy rows resolve consistently with paged search.
    /// </para>
    ///
    /// <para>
    /// PROJECTED THROUGH THE SAME <see cref="Project"/> METHOD as the paged path, which is also what
    /// makes both paths report the row's <c>TenantId</c> to the registry. See that method for why one
    /// shared projection rather than two.
    /// </para>
    /// </summary>
    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (currentUser is null || scopeResolver is null)
        {
            return null;
        }

        var restricted = await restrictedFields.GetRestrictedFieldsAsync("staff-members", ct);
        if (restricted.Overlaps(StaffProjectionFields))
        {
            return null;
        }

        if (!string.Equals(entityTypeKey, StaffMemberKey, StringComparison.OrdinalIgnoreCase))
        {
            // Same fail-closed guard as SearchAsync's, for the same reason.
            return null;
        }

        var staff = await staffMembers.GetLookupByIdAsync(
            entityId,
            scope.TenantIds,
            scope.AllowsPlatformRows,
            ct
        );
        if (staff is null)
        {
            return null;
        }

        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                scopeResolver,
                currentUser,
                staff.HomeBranchId,
                ct,
                staff.TenantId
            )
        )
        {
            return null;
        }

        // The repository returns only rows in the exact authorized scope and branch.
        return Project(staff, includeJobTitle: !restricted.Contains(nameof(StaffMember.JobTitle)));
    }

    /// <summary>
    /// One projection, shared by both paths, carrying the row's own <c>TenantId</c> so the registry can
    /// apply the caller's scope to it. A second projection written inline on the by-id path would be
    /// free to drift wider than the picker's -- and the direction it drifts is toward more PII, since a
    /// single-row read always looks like it can afford one more field -- or to forget the tenant id,
    /// which would make every row of that path invisible to a tenant caller.
    /// </summary>
    private static EntityLookupRow Project(StaffMember staff, bool includeJobTitle) =>
        new(
            new EntityLookupItem(
                staff.Id,
                BuildDisplayName(staff.FirstName, staff.LastName, staff.Id),
                // JobTitle, not Email. A picker needs to tell two people called Ahmed apart, which a job
                // title does; it does not need their email address, so this projection does not carry one.
                includeJobTitle ? staff.JobTitle : null,
                // staff.IsActive -- the `new bool IsActive` StaffMember declares to SHADOW
                // Entity<TId>.IsActive, NOT the base property (that shadow means the base's `= true`
                // initialiser never runs, so a freshly-constructed-but-unpersisted instance defaults to
                // false). It is genuinely populated: CreateStaffMemberCommandHandler and
                // UpdateStaffMemberCommandHandler both set it from the request DTO, and
                // StaffMemberMaps reads the same property into StaffMemberResponse and
                // StaffMemberListResponse -- the staff list screen's own active/inactive column. Reading it
                // here instead of hardcoding true is what keeps the picker and that screen agreeing about
                // which staff are dormant.
                IsActive: staff.IsActive
            ),
            staff.TenantId
        );

    private static readonly HashSet<string> StaffProjectionFields = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        nameof(StaffMember.FirstName),
        nameof(StaffMember.LastName),
        nameof(StaffMember.IsActive),
    };

    private static readonly HashSet<string> StaffSearchFields = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        nameof(StaffMember.FirstName),
        nameof(StaffMember.LastName),
        nameof(StaffMember.Email),
    };

    /// <summary>
    /// Never returns blank. A row whose name columns are somehow both empty still has to be
    /// selectable and distinguishable, so it falls back to the id rather than rendering as an
    /// unclickable-looking gap in the list.
    /// </summary>
    private static string BuildDisplayName(string? first, string? last, Guid id)
    {
        var name = $"{first} {last}".Trim();
        return name.Length > 0 ? name : id.ToString();
    }
}
