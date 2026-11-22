using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Services;

/// <summary>
/// Makes OrganizationCore teams selectable from another module's picker, and resolvable by id
/// so a stored <c>EntityReference</c> to a team can render a name.
///
/// Reads through the owning repository's lookup-specific page and by-ID methods. For a tenant list
/// authorized by the registry, the repository applies that exact list before search/count/page and
/// restores soft-delete filtering if it bypasses the narrower ambient home-tenant filter for hierarchy
/// scope. Platform scope retains ambient filtering. Nothing here reaches around the repository. The
/// registry requires <c>teams.view</c>; this provider separately enforces team field restrictions before
/// a name predicate, count, projection, or by-id label is evaluated.
///
/// <para>
/// The effective tenant scope is pushed into the owning repository's lookup query before match,
/// count, sort, and pagination. Tenant-bounded calls exclude platform-owned rows. The registry still
/// rechecks returned rows as defense in depth.
/// </para>
///
/// <para>
/// A NOTE THE OTHER PROVIDERS DO NOT NEED: <c>GetTeamsQueryHandler</c> does not consult
/// <see cref="IDataScopeService"/> at all, so the teams SCREEN is the ambient filter and nothing more —
/// which means that screen's platform-row behavior differs from this picker. The lookup provider follows
/// the registry's authorized tenant set (including hierarchy IDs when granted) and continues to exclude
/// platform-owned records from tenant-bounded calls. It does not change the separate list-screen policy.
/// </para>
///
/// <para>
/// A TEAM IS A STRUCTURE, NOT A PERSON, AND THAT CHANGES THE PROJECTION QUESTION — but the answer here
/// lands in the same place as the person providers' for an entirely different reason, so it is worth
/// saying why rather than copying their conclusion. The people providers refuse a secondary line
/// because every available disambiguator is PII (an email address, a date of birth, whether the person
/// is a minor). A team has no PII to refuse. What it has is <c>DepartmentId</c> and a
/// <c>DepartmentNavigation</c> — and the department's NAME is not on this row. Reaching it would mean a
/// join <see cref="ITeamRepository.GetPagedAsync"/> does not make, which on an <c>AsNoTracking</c> query
/// yields either null or a per-row lazy load, and would put a field in the picker that
/// <c>TeamListResponse</c> (Id and Name, nothing else) does not put on the screen. So:
/// <c>Secondary</c> is null because there is nothing on the row worth showing, not because what is
/// there is too sensitive to show. Two identically-named teams in different departments therefore
/// render identically, and the correct fix for that is a department name on the module's own paged
/// projection, not a cross-module join hidden inside a picker.
/// </para>
///
/// <para>
/// (<c>OrganizationBranchLookupProvider</c> reaches the OPPOSITE answer on the same question, which is
/// the evidence that it was asked per type: a branch carries <c>TimeZone</c>, an operational attribute
/// already on <c>BranchListResponse</c>, so its picker can disambiguate and this one cannot.)
/// </para>
/// </summary>
public sealed class OrganizationTeamLookupProvider(
    ITeamRepository teams,
    IRestrictedFieldsResolver restrictedFields
) : IEntityLookupProvider
{
    public const string TeamKey = "organization.team";

    public IReadOnlyList<string> HandledKeys { get; } = [TeamKey];
    public bool EnforcesScopeInSearchQuery => true;
    public bool EnforcesFieldVisibilityForResolution => true;

    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFields.GetRestrictedFieldsAsync("teams", ct);
        if (restricted.Contains(nameof(Team.Name)) || restricted.Contains(nameof(Team.IsActive)))
        {
            // Name participates in candidate matching and is returned as DisplayName; IsActive is
            // part of the fixed lookup DTO. Do not query matching rows or counts when either field is
            // restricted. The empty shape matches a search with no candidates.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        if (!string.Equals(request.EntityTypeKey, TeamKey, StringComparison.OrdinalIgnoreCase))
        {
            // Unreachable through the registry, which resolves by HandledKeys. Guarded so a future
            // second key added to HandledKeys without a branch here fails closed rather than returning
            // teams under some other entity type's name -- and this module has five sibling entity
            // types whose keys differ from this one by a single word.
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        // No sort argument to pass: this repository has no sort parameter and orders by CreatedAt
        // descending internally, which is stable across calls -- the property a paged picker needs, so
        // that page 2 does not repeat rows from page 1. Where HrmsStaffLookupProvider passes an explicit
        // sort for exactly this reason, here the repository already settles it.
        var (items, totalCount) = await teams.GetLookupPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            scope.TenantIds,
            scope.AllowsPlatformRows,
            ct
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
    /// The by-id companion to <see cref="SearchAsync"/> — same repository, same ambient tenant and
    /// soft-delete filters, same <see cref="Project"/> method, so a team the picker declines to offer
    /// cannot be named through a reference instead.
    ///
    /// <para>
    /// A platform-owned team DOES come back from here, because the ambient filter admits
    /// <c>TenantId == null</c> to every tenant. The registry collapses it into the same null-shaped
    /// NotFound a deleted row produces, which is the equivalence the tests pin end to end rather than
    /// take on trust.
    /// </para>
    /// </summary>
    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFields.GetRestrictedFieldsAsync("teams", ct);
        if (restricted.Contains(nameof(Team.Name)) || restricted.Contains(nameof(Team.IsActive)))
        {
            return null;
        }

        if (!string.Equals(entityTypeKey, TeamKey, StringComparison.OrdinalIgnoreCase))
        {
            // Same fail-closed guard as SearchAsync's, for the same reason.
            return null;
        }

        var team = await teams.GetLookupByIdAsync(entityId, scope.TenantIds, ct);

        return team is null ? null : Project(team);
    }

    /// <summary>
    /// One projection, shared by both paths, carrying the row's own <c>TenantId</c> so the registry can
    /// apply the caller's scope. A second projection written inline on the by-id path would be free to
    /// drift -- here toward the department, since a single-row read is exactly where a navigation
    /// property looks affordable -- or to forget the tenant id, which would make every row of that path
    /// invisible to a tenant caller.
    /// </summary>
    private static EntityLookupRow Project(Team team) =>
        new(
            new EntityLookupItem(
                team.Id,
                BuildDisplayName(team.Name, team.Id),
                // Null -- see the class comment for why "nothing worth showing" and not "too sensitive to
                // show" is the reason, and why the branch provider answers differently.
                Secondary: null,
                // The entity's own IsActive rather than a hardcoded true. OrganizationCore never sets it
                // today -- no command touches it and no DTO renders it -- so the two are the same value
                // right now, which is what makes reading it free of any new disclosure. The difference
                // appears the day this module grows a deactivate command: a hardcoded true would start
                // lying in a picker, silently, while a read stays correct.
                IsActive: team.IsActive
            ),
            team.TenantId
        );

    /// <summary>
    /// Never returns blank. <c>Team.Name</c> is non-nullable in the model but an empty or
    /// whitespace-only string still reaches here from the database, and a textless row cannot be
    /// searched for, reported, or told apart from another textless row -- so it falls back to the id
    /// rather than rendering as an unclickable-looking gap in the list. Same ruling as
    /// <c>HrmsStaffLookupProvider</c>, on a single column rather than two.
    /// </summary>
    private static string BuildDisplayName(string? name, Guid id)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        return trimmed.Length > 0 ? trimmed : id.ToString();
    }
}
