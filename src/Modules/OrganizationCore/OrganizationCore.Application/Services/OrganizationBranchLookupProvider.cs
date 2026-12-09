using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Services;

/// <summary>
/// Makes OrganizationCore branches selectable from another module's picker, and resolvable by
/// id so a stored <c>EntityReference</c> to a branch can render a name.
///
/// Reads through the owning repository's scoped, bounded fuzzy lookup query and its dedicated
/// tenant-scoped by-id query. Nothing here reaches around the repository. The registry requires
/// <c>branches.view</c>; this provider separately enforces branch field restrictions before a name
/// predicate, count, projection, or by-id label is evaluated.
///
/// <para>
/// The effective tenant scope is pushed into the owning repository's lookup query before match,
/// count, sort, and pagination. The repository keeps the normal ambient tenant and soft-delete filters;
/// this additional predicate excludes platform-owned rows from tenant-scoped pages and counts. The
/// registry still rechecks returned rows as defense in depth.
/// </para>
///
/// <para>
/// <c>TimeZone</c> is an operational disambiguator already present in the branch-list projection, but
/// is omitted whenever branch FLS restricts it. The provider never treats <c>branches.view</c> as a
/// substitute for field-level authorization.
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
public sealed partial class OrganizationBranchLookupProvider(
    IBranchRepository branches,
    IRestrictedFieldsResolver restrictedFields,
    ICurrentUser? currentUser = null,
    IOperationalScopeAccessResolver? scopeResolver = null
) : IEntityLookupProvider
{
    public const string BranchKey = "organization.branch";

    public IReadOnlyList<string> HandledKeys { get; } = [BranchKey];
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

        var restricted = await restrictedFields.GetRestrictedFieldsAsync("branches", ct);
        if (
            restricted.Contains(nameof(Branch.Name)) || restricted.Contains(nameof(Branch.IsActive))
        )
        {
            // Name participates in candidate matching and is returned as DisplayName; IsActive is
            // part of the fixed lookup DTO. Return the same empty shape as no matches so neither
            // restricted-field policy nor matching/count information is disclosed.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        if (!string.Equals(request.EntityTypeKey, BranchKey, StringComparison.OrdinalIgnoreCase))
        {
            // Unreachable through the registry, which resolves by HandledKeys. Guarded so a future
            // second key added to HandledKeys without a branch here fails closed rather than returning
            // branches under some other entity type's name.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        var (items, totalCount, mayHaveMoreResults) = await ExecuteScopedFuzzySearchAsync(
            request,
            scope,
            ct
        );

        var includeTimeZone = !restricted.Contains(nameof(Branch.TimeZone));
        var projected = items.Select(branch => Project(branch, includeTimeZone)).ToList();

        return new PagedResult<EntityLookupRow>(
            projected,
            totalCount,
            request.Page,
            request.PageSize,
            mayHaveMoreResults
        );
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

        var restricted = await restrictedFields.GetRestrictedFieldsAsync("branches", ct);
        if (
            restricted.Contains(nameof(Branch.Name)) || restricted.Contains(nameof(Branch.IsActive))
        )
        {
            return null;
        }

        if (!string.Equals(entityTypeKey, BranchKey, StringComparison.OrdinalIgnoreCase))
        {
            // Same fail-closed guard as SearchAsync's, for the same reason.
            return null;
        }

        var branch = await branches.GetLookupByIdAsync(entityId, scope.TenantIds, ct);
        if (branch is null)
        {
            return null;
        }

        if (!await CanAccessResolvedBranchAsync(branch, scope, ct))
        {
            return null;
        }

        return Project(branch, includeTimeZone: !restricted.Contains(nameof(Branch.TimeZone)));
    }

    /// <summary>
    /// One projection, shared by both paths, carrying the row's own <c>TenantId</c> so the registry can
    /// apply the caller's scope. A second projection written inline on the by-id path would be free to
    /// drift -- here toward the business unit, since a single-row read is exactly where a navigation
    /// property looks affordable -- or to forget the tenant id, which would make every row of that path
    /// invisible to a tenant caller.
    /// </summary>
    private static EntityLookupRow Project(Branch branch, bool includeTimeZone) =>
        new(
            new EntityLookupItem(
                branch.Id,
                BuildDisplayName(branch.Name, branch.Id),
                // TimeZone, and only TimeZone -- see the class comment for why a structure's operational
                // attribute is admissible where a person's disambiguators were not, and for what is still
                // refused. Whitespace is normalised to null so an all-blank column renders as no secondary
                // line rather than as an empty one.
                Secondary: !includeTimeZone || string.IsNullOrWhiteSpace(branch.TimeZone)
                    ? null
                    : branch.TimeZone.Trim(),
                // The entity's own IsActive rather than a hardcoded true, for the reason
                // OrganizationTeamLookupProvider states: identical today because nothing in this module
                // sets it, and the difference only appears the day a deactivate command lands -- at which
                // point a hardcoded true would start lying in a picker while a read stays correct.
                IsActive: branch.IsActive
            ),
            branch.TenantId
        );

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
