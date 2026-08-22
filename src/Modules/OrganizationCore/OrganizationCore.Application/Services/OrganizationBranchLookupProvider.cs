using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Services;

/// <summary>
/// Wave 4.2. Makes OrganizationCore branches selectable from another module's picker, and resolvable by
/// id so a stored <c>EntityReference</c> to a branch can render a name.
///
/// Reads through <see cref="IBranchRepository.GetPagedAsync"/> — the identical call
/// <c>GetBranchesQueryHandler</c> makes for the branches list screen, and
/// <c>IReadRepository.GetByIdAsync</c> for the single row, which is what
/// <c>GetBranchByIdQueryHandler</c> uses. Nothing here reaches around the repository, and nothing here
/// checks permissions — <see cref="IEntityLookupRegistry"/> has already required <c>branches.view</c>
/// before dispatching.
///
/// <para>
/// THE SCOPE IS RECEIVED BUT CANNOT BE PUSHED DOWN, and the platform-row hazard is live:
/// <c>Branch.TenantId</c> is nullable and <c>Branch</c> is <c>ITenantAwareEntity</c>, so the ambient EF
/// filter (<c>TenantId == null || TenantId == CurrentTenantId</c>) admits a platform-owned branch to
/// every tenant's DbSet. <see cref="IBranchRepository.GetPagedAsync"/> takes no tenant list, so the row
/// is reported upward with its real <c>TenantId</c> and the registry drops it for a tenant caller. See
/// <c>OrganizationTeamLookupProvider</c> for the note about the branches SCREEN not resolving a data
/// scope either, and why the picker being narrower than it is the permitted direction.
/// </para>
///
/// <para>
/// A BRANCH IS A STRUCTURE, NOT A PERSON, AND HERE THAT CHANGES THE ANSWER — which is the whole point
/// of asking the question per type instead of once. The person providers refuse a secondary line
/// because every candidate is PII: an email address, a date of birth, whether the person is a minor.
/// A branch has no such field. Its candidate is <c>TimeZone</c>, which is an operational attribute of a
/// site's working hours, is already on <c>BranchListResponse</c> — the branches list screen renders it
/// today — and is exactly what tells two branches called "Main" apart when one is
/// <c>Africa/Cairo</c> and the other <c>Asia/Riyadh</c>. Carrying it therefore discloses nothing to a
/// holder of <c>branches.view</c> that the screen behind that same permission does not already show,
/// and keeps the projection narrower-or-equal to its source, which is the rule
/// <see cref="EntityLookupItem"/> states.
/// </para>
///
/// <para>
/// WHAT IS STILL REFUSED, so that "structures are less sensitive" does not turn into "anything goes".
/// <c>BusinessUnitId</c> is not carried: a raw foreign key is not a label, it would be a second
/// module-internal identifier on the wire next to an id this seam deliberately encrypts, and
/// <c>BusinessUnitNavigation</c>'s name is not on the row for the same reason the team provider will
/// not reach for its department's — a join the repository does not make. And no audit column
/// (<c>CreatedBy</c>, <c>ModifiedBy</c>) goes in either: those are person ids wearing a structure's
/// clothes, and <c>BranchResponse</c> exposes only the timestamps, not the actors.
/// </para>
/// </summary>
public sealed class OrganizationBranchLookupProvider(IBranchRepository branches) : IEntityLookupProvider
{
    public const string BranchKey = "organization.branch";

    public IReadOnlyList<string> HandledKeys { get; } = [BranchKey];

    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request, EntityLookupScope scope, CancellationToken ct)
    {
        if (!string.Equals(request.EntityTypeKey, BranchKey, StringComparison.OrdinalIgnoreCase))
        {
            // Unreachable through the registry, which resolves by HandledKeys. Guarded so a future
            // second key added to HandledKeys without a branch here fails closed rather than returning
            // branches under some other entity type's name.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        // No sort argument to pass -- this repository orders by CreatedAt descending internally, which
        // is stable across calls, so page 2 of a picker cannot repeat page 1's rows. Same situation as
        // OrganizationTeamLookupProvider.
        var (items, totalCount) = await branches.GetPagedAsync(
            request.Page, request.PageSize, request.Search, ct);

        var projected = items.Select(Project).ToList();

        return new PagedResult<EntityLookupRow>(projected, totalCount, request.Page, request.PageSize);
    }

    /// <summary>
    /// The by-id companion to <see cref="SearchAsync"/> — same repository, same ambient tenant and
    /// soft-delete filters, same <see cref="Project"/> method, so a branch the picker declines to offer
    /// cannot be named through a reference instead.
    ///
    /// <para>
    /// A platform-owned branch DOES come back from here, because the ambient filter admits
    /// <c>TenantId == null</c> to every tenant. The registry collapses it into the same null-shaped
    /// NotFound a deleted row produces; the tests assert that through the real registry rather than
    /// inferring it from the seam's contract.
    /// </para>
    /// </summary>
    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey, Guid entityId, EntityLookupScope scope, CancellationToken ct)
    {
        if (!string.Equals(entityTypeKey, BranchKey, StringComparison.OrdinalIgnoreCase))
        {
            // Same fail-closed guard as SearchAsync's, for the same reason.
            return null;
        }

        var branch = await branches.GetByIdAsync(entityId, ct);

        return branch is null ? null : Project(branch);
    }

    /// <summary>
    /// One projection, shared by both paths, carrying the row's own <c>TenantId</c> so the registry can
    /// apply the caller's scope. A second projection written inline on the by-id path would be free to
    /// drift -- here toward the business unit, since a single-row read is exactly where a navigation
    /// property looks affordable -- or to forget the tenant id, which would make every row of that path
    /// invisible to a tenant caller.
    /// </summary>
    private static EntityLookupRow Project(Branch branch) => new(
        new EntityLookupItem(
            branch.Id,
            BuildDisplayName(branch.Name, branch.Id),
            // TimeZone, and only TimeZone -- see the class comment for why a structure's operational
            // attribute is admissible where a person's disambiguators were not, and for what is still
            // refused. Whitespace is normalised to null so an all-blank column renders as no secondary
            // line rather than as an empty one.
            Secondary: string.IsNullOrWhiteSpace(branch.TimeZone) ? null : branch.TimeZone.Trim(),
            // The entity's own IsActive rather than a hardcoded true, for the reason
            // OrganizationTeamLookupProvider states: identical today because nothing in this module
            // sets it, and the difference only appears the day a deactivate command lands -- at which
            // point a hardcoded true would start lying in a picker while a read stays correct.
            IsActive: branch.IsActive),
        branch.TenantId);

    /// <summary>
    /// Never returns blank. <c>Branch.Name</c> is non-nullable in the model but an empty or
    /// whitespace-only string still reaches here from the database, and a textless row cannot be
    /// searched for, reported, or told apart from another textless row -- so it falls back to the id.
    /// Note that the fallback is the id and NOT the time zone, even though one is usually present: a
    /// time zone is shared by every branch in a region, so it would produce a list of rows that all
    /// look like each other, which is the exact failure the fallback exists to avoid.
    /// </summary>
    private static string BuildDisplayName(string? name, Guid id)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        return trimmed.Length > 0 ? trimmed : id.ToString();
    }
}
