using Core.Application.Abstractions;
using Core.Application.Common;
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
/// THE SCOPE IS RECEIVED BUT CANNOT BE PUSHED DOWN, and that is worth stating rather than leaving as
/// an apparently-ignored parameter. <see cref="IStaffMemberRepository.GetPagedAsync"/> takes page,
/// size, search and sort — no tenant list — because it exists to serve the staff list SCREEN, whose
/// tenancy is entirely the ambient EF filter's job. Adding a tenant parameter to it would change the
/// module's own list contract from inside a picker, which is the wrong direction of dependency. So
/// this provider reports each row's <c>TenantId</c> and lets
/// <see cref="IEntityLookupRegistry"/> drop what the caller's scope forbids. The security guarantee is
/// unaffected — the registry's check is the one that decides — and the only cost is that
/// <c>TotalCount</c> can over-report by the number of PLATFORM-OWNED staff rows in the deployment,
/// since <c>StaffMember.TenantId</c> is nullable and the ambient filter admits nulls to every tenant.
/// </para>
///
/// Only <c>hrms.staff-member</c> is handled. The other six Hrms entity types in
/// <see cref="Core.Application.CoreEntityTypeCatalog"/> have no picker asking for them yet, and a
/// provider that claimed a key it could not actually project would be worse than one that declines
/// it: the registry would stop reporting the dependency as unavailable.
/// </summary>
public sealed class HrmsStaffLookupProvider(IStaffMemberRepository staffMembers) : IEntityLookupProvider
{
    public const string StaffMemberKey = "hrms.staff-member";

    public IReadOnlyList<string> HandledKeys { get; } = [StaffMemberKey];

    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request, EntityLookupScope scope, CancellationToken ct)
    {
        if (!string.Equals(request.EntityTypeKey, StaffMemberKey, StringComparison.OrdinalIgnoreCase))
        {
            // Unreachable through the registry, which resolves by HandledKeys. Guarded anyway so a
            // future second key added to HandledKeys without a branch here fails closed instead of
            // silently returning staff members under the wrong key.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        // Sort explicitly rather than relying on the repository's default: an unstable order makes
        // page 2 of a picker repeat rows the caller already saw on page 1.
        var (items, totalCount) = await staffMembers.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            sortBy: "FirstName",
            sortDirection: "asc",
            ct);

        var projected = items.Select(Project).ToList();

        return new PagedResult<EntityLookupRow>(projected, totalCount, request.Page, request.PageSize);
    }

    /// <summary>
    /// The by-id companion to <see cref="SearchAsync"/>, added so a stored reference can render the
    /// same label the user picked it by.
    ///
    /// <para>
    /// Reads through <see cref="IStaffMemberRepository.GetByIdAsync"/> -- the base
    /// <c>IReadRepository</c> method, which goes through the same tenant-filtered, soft-delete-filtered
    /// DbSet <c>GetPagedAsync</c> above does. No <c>IgnoreQueryFilters</c>, no second context, no raw
    /// SQL: a staff member the picker would refuse to offer must not become nameable just because
    /// someone holds their id. That equivalence is the whole reason this method exists here rather
    /// than in the referencing module.
    /// </para>
    ///
    /// <para>
    /// PROJECTED THROUGH THE SAME <see cref="Project"/> METHOD as the paged path, which is also what
    /// makes both paths report the row's <c>TenantId</c> to the registry. See that method for why one
    /// shared projection rather than two.
    /// </para>
    /// </summary>
    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey, Guid entityId, EntityLookupScope scope, CancellationToken ct)
    {
        if (!string.Equals(entityTypeKey, StaffMemberKey, StringComparison.OrdinalIgnoreCase))
        {
            // Same fail-closed guard as SearchAsync's, for the same reason.
            return null;
        }

        var staff = await staffMembers.GetByIdAsync(entityId, ct);

        // Null covers deleted, soft-deleted, and another tenant's row indistinguishably -- the
        // repository's own filters make those three the same observation from in here, which is
        // exactly what IEntityLookupRegistry.ResolveAsync's contract requires. A platform-owned row
        // DOES come back from here (the ambient filter admits TenantId == null to everyone); the
        // registry is what turns it into the same null-shaped answer for a tenant caller, so that this
        // path and the paged path cannot disagree about it.
        return staff is null ? null : Project(staff);
    }

    /// <summary>
    /// One projection, shared by both paths, carrying the row's own <c>TenantId</c> so the registry can
    /// apply the caller's scope to it. A second projection written inline on the by-id path would be
    /// free to drift wider than the picker's -- and the direction it drifts is toward more PII, since a
    /// single-row read always looks like it can afford one more field -- or to forget the tenant id,
    /// which would make every row of that path invisible to a tenant caller.
    /// </summary>
    private static EntityLookupRow Project(StaffMember staff) => new(
        new EntityLookupItem(
            staff.Id,
            BuildDisplayName(staff.FirstName, staff.LastName, staff.Id),
            // JobTitle, not Email. A picker needs to tell two people called Ahmed apart, which a job
            // title does; it does not need their email address, so this projection does not carry one.
            staff.JobTitle,
            // staff.IsActive -- the `new bool IsActive` StaffMember declares to SHADOW
            // Entity<TId>.IsActive, NOT the base property (that shadow means the base's `= true`
            // initialiser never runs, so a freshly-constructed-but-unpersisted instance defaults to
            // false). It is genuinely populated: CreateStaffMemberCommandHandler and
            // UpdateStaffMemberCommandHandler both set it from the request DTO, and
            // StaffMemberMappingRule reads the same property into StaffMemberResponse and
            // StaffMemberListResponse -- the staff list screen's own active/inactive column. Reading it
            // here instead of hardcoding true is what keeps the picker and that screen agreeing about
            // which staff are dormant.
            IsActive: staff.IsActive),
        staff.TenantId);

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
