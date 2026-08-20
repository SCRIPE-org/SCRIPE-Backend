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
