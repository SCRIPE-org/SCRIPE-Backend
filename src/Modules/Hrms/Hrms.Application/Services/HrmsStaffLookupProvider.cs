using Core.Application.Abstractions;
using Core.Application.Common;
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
/// Only <c>hrms.staff-member</c> is handled. The other six Hrms entity types in
/// <see cref="Core.Application.CoreEntityTypeCatalog"/> have no picker asking for them yet, and a
/// provider that claimed a key it could not actually project would be worse than one that declines
/// it: the registry would stop reporting the dependency as unavailable.
/// </summary>
public sealed class HrmsStaffLookupProvider(IStaffMemberRepository staffMembers) : IEntityLookupProvider
{
    public const string StaffMemberKey = "hrms.staff-member";

    public IReadOnlyList<string> HandledKeys { get; } = [StaffMemberKey];

    public async Task<PagedResult<EntityLookupItem>> SearchAsync(
        EntityLookupRequest request, CancellationToken ct)
    {
        if (!string.Equals(request.EntityTypeKey, StaffMemberKey, StringComparison.OrdinalIgnoreCase))
        {
            // Unreachable through the registry, which resolves by HandledKeys. Guarded anyway so a
            // future second key added to HandledKeys without a branch here fails closed instead of
            // silently returning staff members under the wrong key.
            return PagedResult<EntityLookupItem>.Empty(request.Page, request.PageSize);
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

        var projected = items
            .Select(s => new EntityLookupItem(
                s.Id,
                BuildDisplayName(s.FirstName, s.LastName, s.Id),
                // JobTitle, not Email. A picker needs to tell two people called Ahmed apart, which a
                // job title does; it does not need their email address, so this projection does not
                // carry one.
                s.JobTitle,
                // Hrms has no active/inactive flag on StaffMember, and a soft-deleted row is already
                // excluded by the repository, so every row that reaches here is selectable.
                IsActive: true))
            .ToList();

        return new PagedResult<EntityLookupItem>(projected, totalCount, request.Page, request.PageSize);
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
    /// PROJECTED THROUGH THE SAME TWO HELPERS as the paged path -- <see cref="BuildDisplayName"/> and
    /// the same JobTitle-not-Email secondary. A second projection written here would be free to drift
    /// wider than the picker's, and the direction it would drift is toward more PII, since a
    /// single-row read always looks like it can afford one more field.
    /// </para>
    /// </summary>
    public async Task<EntityLookupItem?> ResolveAsync(
        string entityTypeKey, Guid entityId, CancellationToken ct)
    {
        if (!string.Equals(entityTypeKey, StaffMemberKey, StringComparison.OrdinalIgnoreCase))
        {
            // Same fail-closed guard as SearchAsync's, for the same reason.
            return null;
        }

        var staff = await staffMembers.GetByIdAsync(entityId, ct);

        // Null covers deleted, soft-deleted, and another tenant's row indistinguishably -- the
        // repository's own filters make those three the same observation from in here, which is
        // exactly what IEntityLookupRegistry.ResolveAsync's contract requires.
        return staff is null
            ? null
            : new EntityLookupItem(
                staff.Id,
                BuildDisplayName(staff.FirstName, staff.LastName, staff.Id),
                staff.JobTitle,
                IsActive: true);
    }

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
