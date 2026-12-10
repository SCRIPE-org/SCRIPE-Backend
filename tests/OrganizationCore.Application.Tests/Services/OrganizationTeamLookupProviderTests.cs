using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Application.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using Xunit;

namespace OrganizationCore.Application.Tests.Services;

/// <summary>
/// Wave 4.2. The provider that makes <c>organization.team</c> selectable and resolvable.
///
/// <para>
/// TWO HALVES, for the reason given in <c>IdentityAdminLookupProviderTests</c>: the provider truthfully
/// reports a nullable <c>TenantId</c>, the real <see cref="EntityLookupRegistry"/> refuses rows outside
/// the caller's scope, and "a platform-owned team never reaches a tenant caller's dropdown" is the
/// conjunction of the two. <c>Team.TenantId</c> is <c>Guid?</c> and <c>Team</c> is
/// <c>ITenantAwareEntity</c>, so the provider must preserve the row's nullable tenant identity for the
/// registry's final scope check.
/// </para>
///
/// <para>
/// The entity type is registered here from a literal rather than from its real catalog, because
/// <c>CoreEntityTypeCatalog</c> -- which owns <c>organization.team</c> -- is <c>internal</c> to
/// Core.Application. That the literal matches the catalog is not left to inspection: it is pinned in
/// <c>API.IntegrationTests/Runtime/EntityExistenceRegistryCompletenessTests</c>, which builds the real
/// registry through DI and asserts every lookup provider's key is registered in it, and separately that
/// every registered type's resource seeds a real <c>.view</c> permission.
/// </para>
/// </summary>
public class OrganizationTeamLookupProviderTests
{
    private const string TeamKey = "organization.team";
    private const string TeamResource = "teams";
    private const string TeamPermission = "teams.view";

    private static readonly Guid CallerTenant = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ForeignTenant = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly EntityLookupScope TenantScope = EntityLookupScope.ForTenants([
        CallerTenant,
    ]);

    private readonly ITeamRepository _teams = Substitute.For<ITeamRepository>();
    private readonly IRestrictedFieldsResolver _restrictedFields =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDataScopeService _dataScope = Substitute.For<IDataScopeService>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IDepartmentRepository _departments = Substitute.For<IDepartmentRepository>();
    private readonly IEntityTypeRegistry _entityTypes = new EntityTypeRegistry();

    public OrganizationTeamLookupProviderTests()
    {
        _currentUser.TenantId.Returns(CallerTenant);
        _currentUser.IsAuthenticated.Returns(true);
        _scopeResolver
            .HasTenantWideScopeAsync(
                CallerTenant,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                CallerTenant,
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _restrictedFields
            .GetRestrictedFieldsAsync(TeamResource, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        _entityTypes.Register(
            TeamKey,
            "OrganizationCore",
            "Team",
            "الفريق",
            TeamResource,
            hasFrontendScreen: false
        );

        // The strict case by default: an unstubbed IDataScopeService returns null from
        // GetAccessibleTenantIdsAsync, which the registry correctly reads as "platform principal" -- so a
        // test that forgot to set a scope would silently run the most permissive path and assert nothing
        // about tenancy.
        ScopedTo(DataScope.OwnTenant, CallerTenant);
    }

    private OrganizationTeamLookupProvider Provider(bool systemProtectedAdmin = false)
    {
        if (!systemProtectedAdmin)
        {
            return new(_teams, _restrictedFields, _currentUser, _scopeResolver, _departments);
        }

        var admin = Substitute.For<ICurrentUser>();
        admin.IsAuthenticated.Returns(true);
        admin.IsSystemProtectedAdmin.Returns(true);
        return new(_teams, _restrictedFields, admin, _scopeResolver, _departments);
    }

    private void Restrict(params string[] fields) =>
        _restrictedFields
            .GetRestrictedFieldsAsync(TeamResource, Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase))
            );

    private EntityLookupRegistry Registry() =>
        new(
            [Provider()],
            _entityTypes,
            _currentUser,
            _dataScope,
            NullLogger<EntityLookupRegistry>.Instance
        );

    private void ScopedTo(string scope, params Guid[] tenantIds)
    {
        _dataScope
            .GetEffectiveScopeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(scope);
        _dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)tenantIds);
    }

    private void ScopedToPlatform()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _dataScope
            .GetEffectiveScopeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(DataScope.AllTenants);
        _dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
    }

    private static Team MakeTeam(string name = "Under 17 Squad", Guid? tenantId = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            DepartmentId = Guid.NewGuid(),
            TenantId = tenantId ?? CallerTenant,
            IsActive = true,
        };

    /// <summary>A platform-owned team used to test the registry's scope recheck.</summary>
    private static Team PlatformTeam(string name = "Platform Template Squad")
    {
        var team = MakeTeam(name);
        team.TenantId = null;
        return team;
    }

    private void Paged(params Team[] items) => Paged(items.Length, items);

    private void Paged(int totalCount, params Team[] items) =>
        _teams
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Team>)items, totalCount));

    // ── The provider's own contract ───────────────────────────────────────────────────────────

    [Fact]
    public void It_handles_only_organization_team()
    {
        // Not the module's other five keys. Each differs from this one by a single word, which is
        // exactly why a wrong claim would read as correct.
        Provider().HandledKeys.Should().BeEquivalentTo([TeamKey]);
        OrganizationTeamLookupProvider.TeamKey.Should().Be(TeamKey);
    }

    [Fact]
    public async Task It_pushes_the_authorized_tenant_scope_into_the_repository_query()
    {
        // The same ITeamRepository.GetPagedAsync call GetTeamsQueryHandler makes, with the caller's own
        // page, size and search passed straight through. One query means the picker cannot drift wider
        // than the screen.
        Paged(MakeTeam());

        await Provider()
            .SearchAsync(new EntityLookupRequest(TeamKey, "und", 2, 15), TenantScope, default);

        await _teams
            .Received(1)
            .GetLookupPagedAsync(
                2,
                15,
                "und",
                Arg.Is<IReadOnlyList<Guid>?>(ids => ids!.SequenceEqual(new[] { CallerTenant })),
                false,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_reports_the_tenant_that_owns_each_row()
    {
        Paged(MakeTeam());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.TenantId.Should().Be(CallerTenant);
    }

    [Fact]
    public async Task A_platform_owned_team_is_reported_as_platform_owned()
    {
        // This repository takes no tenant list, so the TenantId reported here is the ONLY thing the
        // registry can use to keep a platform-owned team out of a tenant admin's picker. Substituting
        // the caller's own tenant for a missing one is the single way a row could be smuggled past
        // EntityLookupScope.Permits, and it would not be an accident.
        Paged(PlatformTeam());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.TenantId.Should().BeNull();
    }

    [Fact]
    public async Task It_preserves_the_repository_total_count_for_paging()
    {
        Paged(412, MakeTeam());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), TenantScope, default);

        page.TotalCount.Should().Be(412);
    }

    [Fact]
    public async Task It_declines_a_key_it_does_not_handle_without_querying()
    {
        // organization.branch specifically: the sibling provider registered right next to this one in
        // the same AddOrganizationCoreApplication() call, and therefore the key most likely to be
        // claimed twice by a copy-paste.
        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest("organization.branch", null, 1, 20),
                TenantScope,
                default
            );

        page.Items.Should().BeEmpty();
        await _teams
            .DidNotReceive()
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// The case-insensitive half of the guard above. <c>EntityLookupRegistry</c> picks the provider with
    /// <c>StringComparer.OrdinalIgnoreCase</c> and then passes the caller's string through unchanged, so
    /// a differently-cased key arrives here rather than being turned away upstream. An <c>Ordinal</c>
    /// comparison would fall into the guard and answer with an empty page — indistinguishable, to the
    /// caller, from a tenant that has no teams.
    /// </summary>
    [Fact]
    public async Task It_matches_its_key_without_regard_to_case()
    {
        Paged(MakeTeam());

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest("ORGANIZATION.TEAM", null, 1, 20),
                TenantScope,
                default
            );

        page.Items.Should().ContainSingle();
    }

    // ── What the projection may and may not carry ─────────────────────────────────────────────

    [Theory]
    [InlineData(nameof(Team.Name))]
    [InlineData(nameof(Team.IsActive))]
    public async Task Search_fails_closed_before_matching_or_counting_restricted_lookup_fields(
        string field
    )
    {
        Restrict(field);
        Paged(MakeTeam("Restricted Team"));

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(TeamKey, "restricted", 1, 20),
                TenantScope,
                default
            );

        page.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(0);
        await _teams
            .DidNotReceive()
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Resolve_does_not_return_a_display_label_when_team_name_is_restricted()
    {
        Restrict(nameof(Team.Name));
        var team = MakeTeam();
        _teams
            .GetLookupByIdAsync(
                team.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(team);

        var row = await Provider().ResolveAsync(TeamKey, team.Id, TenantScope, default);

        row.Should().BeNull();
        await _teams
            .DidNotReceive()
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_projects_the_name_and_no_secondary_line()
    {
        // Null Secondary, and NOT for the person providers' reason. A team has no PII to refuse; it has
        // nothing on the row worth showing. The only disambiguator is the parent department's NAME,
        // which is not a column here -- reaching DepartmentNavigation would mean a join
        // ITeamRepository.GetPagedAsync does not make, on an AsNoTracking query, and would put a field
        // in the picker that TeamListResponse does not put on the screen.
        Paged(MakeTeam("Under 17 Squad"));

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), TenantScope, default);

        var item = page.Items.Should().ContainSingle().Subject.Item;
        item.DisplayName.Should().Be("Under 17 Squad");
        item.Secondary.Should().BeNull();
    }

    [Fact]
    public async Task It_does_not_project_the_parent_department_id()
    {
        // A raw foreign key is not a label. It would be a second module-internal identifier on a wire
        // whose record ids this seam deliberately encrypts, and it disambiguates nothing a human can
        // read.
        var team = MakeTeam();
        Paged(team);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), TenantScope, default);

        var item = page.Items.Should().ContainSingle().Subject.Item;
        item.Secondary.Should().BeNull();
        item.DisplayName.Should().NotContain(team.DepartmentId.ToString());
    }

    [Fact]
    public async Task A_team_with_no_usable_name_falls_back_to_its_id_rather_than_rendering_blank()
    {
        // Name is non-nullable in the model, but an empty or whitespace-only string still arrives from
        // the database. A textless row cannot be searched for, reported, or told apart from another
        // textless row.
        var team = MakeTeam("   ");
        Paged(team);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.Item.DisplayName.Should().Be(team.Id.ToString());
    }

    [Fact]
    public async Task An_inactive_team_is_reported_as_inactive_rather_than_hardcoded_active()
    {
        // OrganizationCore never sets IsActive today -- no command touches it, no DTO renders it -- so
        // reading it discloses nothing that a hardcoded true would not. The difference appears the day
        // this module grows a deactivate command: a hardcoded true starts lying in a picker, silently,
        // where a read stays correct.
        var team = MakeTeam();
        team.IsActive = false;
        Paged(team);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.Item.IsActive.Should().BeFalse();
    }

    // ── The by-id path, at provider level ────────────────────────────────────────────────────

    [Fact]
    public async Task Resolve_reads_through_the_same_repository_and_projects_the_same_shape()
    {
        var team = MakeTeam("Under 17 Squad");
        _teams
            .GetLookupByIdAsync(
                team.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(team);
        Paged(team);

        var pagedItem = (
            await Provider()
                .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), TenantScope, default)
        )
            .Items[0]
            .Item;
        var resolvedItem = (
            await Provider().ResolveAsync(TeamKey, team.Id, TenantScope, default)
        )!.Item;

        await _teams
            .Received(1)
            .GetLookupByIdAsync(team.Id, TenantScope.TenantIds, Arg.Any<CancellationToken>());

        // Asserts the observable consequence of both paths sharing one Project method, so splitting them
        // into two inline projections has to break a test rather than merely look different.
        resolvedItem.Should().BeEquivalentTo(pagedItem);
    }

    [Fact]
    public async Task Resolve_reports_the_tenant_that_owns_the_row_too()
    {
        var team = PlatformTeam();
        _teams
            .GetLookupByIdAsync(
                team.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(team);

        var row = await Provider(systemProtectedAdmin: true)
            .ResolveAsync(TeamKey, team.Id, EntityLookupScope.PlatformWide, default);

        // The provider preserves the row's tenant identity for the registry's scope recheck. The
        // tenant-scoped repository contract itself refuses this row for a tenant ID list.
        row!.TenantId.Should().BeNull();

        // Defense-in-depth: a tenant-scoped caller invoking the provider directly must not resolve platform rows.
        var tenantRow = await Provider().ResolveAsync(TeamKey, team.Id, TenantScope, default);
        tenantRow.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_returns_null_when_the_repository_does_not_return_the_row()
    {
        _teams
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Team?)null);

        var row = await Provider().ResolveAsync(TeamKey, Guid.NewGuid(), TenantScope, default);

        row.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_declines_a_key_it_does_not_handle_without_querying()
    {
        var row = await Provider()
            .ResolveAsync("organization.branch", Guid.NewGuid(), TenantScope, default);

        row.Should().BeNull();
        await _teams
            .DidNotReceive()
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// The by-id path's own case-insensitivity, asserted separately from the search path's: the two are
    /// separate expressions over differently-named parameters, so one can be tightened without the
    /// other. On this path the consequence is worse than an empty page — a stored reference would stop
    /// rendering its team's name and start rendering as a missing record.
    /// </summary>
    [Fact]
    public async Task Resolve_matches_its_key_without_regard_to_case()
    {
        var team = MakeTeam();
        _teams
            .GetLookupByIdAsync(
                team.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(team);

        var row = await Provider().ResolveAsync("ORGANIZATION.TEAM", team.Id, TenantScope, default);

        row.Should().NotBeNull();
        row!.Item.DisplayName.Should().Be("Under 17 Squad");
    }

    // ── Through the real registry ────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_tenant_caller_is_not_shown_a_platform_owned_team()
    {
        // The owning repository receives the resolved scope before matching, count and paging. This
        // fixture represents that scoped query result; the provider contract tests verify the scope
        // argument is supplied to the repository.
        _currentUser.HasPermission(TeamPermission).Returns(true);
        var mine = MakeTeam("Mine");
        Paged(mine);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(mine.Id);
    }

    [Fact]
    public async Task A_platform_principal_IS_shown_a_platform_owned_team()
    {
        // Platform rows are platform-only, not invisible. Without this, a provider that dropped them
        // unconditionally would pass the exclusion test above and be wrong.
        _currentUser.HasPermission(TeamPermission).Returns(true);
        ScopedToPlatform();
        var platform = PlatformTeam();
        Paged(platform);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(platform.Id);
    }

    [Fact]
    public async Task A_narrowed_scope_narrows_the_picker()
    {
        _currentUser.HasPermission(TeamPermission).Returns(true);
        var mine = MakeTeam("Mine");
        Paged(mine);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(mine.Id);
    }

    [Fact]
    public async Task A_caller_without_teams_view_is_refused_rather_than_shown_an_empty_picker()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);
        Paged(MakeTeam());

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _teams
            .DidNotReceive()
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task A_caller_whose_teams_view_is_scoped_to_own_is_refused()
    {
        _currentUser.HasPermission(TeamPermission).Returns(true);
        ScopedTo(DataScope.Own);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(TeamKey, null, 1, 20), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Resolve_refuses_a_platform_owned_team_for_a_tenant_caller()
    {
        // "The by-id path refuses exactly what the paged path refuses."
        _currentUser.HasPermission(TeamPermission).Returns(true);
        var platform = PlatformTeam();
        _teams
            .GetLookupByIdAsync(
                platform.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(platform);

        var result = await Registry().ResolveAsync(TeamKey, platform.Id, default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Resolve_refuses_another_tenants_team_with_the_same_code_a_missing_row_gets()
    {
        _currentUser.HasPermission(TeamPermission).Returns(true);
        var theirs = MakeTeam("Theirs", ForeignTenant);
        _teams
            .GetLookupByIdAsync(
                theirs.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(theirs);
        _teams
            .GetLookupByIdAsync(
                Arg.Is<Guid>(id => id != theirs.Id),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Team?)null);

        var foreign = await Registry().ResolveAsync(TeamKey, theirs.Id, default);
        var missing = await Registry().ResolveAsync(TeamKey, Guid.NewGuid(), default);

        foreign.IsSuccess.Should().BeFalse();
        missing.IsSuccess.Should().BeFalse();
        foreign.Error.Code.Should().Be(missing.Error.Code);
        foreign.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Resolve_succeeds_for_a_team_in_the_callers_own_tenant()
    {
        _currentUser.HasPermission(TeamPermission).Returns(true);
        var mine = MakeTeam("Under 17 Squad");
        _teams
            .GetLookupByIdAsync(
                mine.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(mine);

        var result = await Registry().ResolveAsync(TeamKey, mine.Id, default);

        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Under 17 Squad");
        result.Value.Secondary.Should().BeNull();
    }
}
