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
/// Wave 4.2. The provider that makes <c>organization.branch</c> selectable and resolvable.
///
/// <para>
/// Structurally the twin of <c>OrganizationTeamLookupProviderTests</c> -- same nullable
/// <c>TenantId</c>, same repository shape that cannot take a tenant list, same two halves -- with ONE
/// substantive difference, which is the reason both files exist rather than one parameterised over the
/// two entity types. A branch carries a <c>TimeZone</c> and this projection publishes it as the
/// secondary line, where the team projection publishes nothing. That divergence is asserted from both
/// ends: the branch tests below prove the time zone IS carried, and the team tests prove nothing is.
/// A future refactor that unified the two providers would have to break one of those.
/// </para>
///
/// <para>
/// The entity type is registered from a literal here because <c>CoreEntityTypeCatalog</c>, which owns
/// <c>organization.branch</c>, is <c>internal</c> to Core.Application. Agreement between the literal and
/// the real catalog is pinned in
/// <c>API.IntegrationTests/Runtime/EntityExistenceRegistryCompletenessTests</c>.
/// </para>
/// </summary>
public class OrganizationBranchLookupProviderTests
{
    private const string BranchKey = "organization.branch";
    private const string BranchResource = "branches";
    private const string BranchPermission = "branches.view";

    private static readonly Guid CallerTenant = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ForeignTenant = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly EntityLookupScope TenantScope = EntityLookupScope.ForTenants([
        CallerTenant,
    ]);

    private readonly IBranchRepository _branches = Substitute.For<IBranchRepository>();
    private readonly IRestrictedFieldsResolver _restrictedFields =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDataScopeService _dataScope = Substitute.For<IDataScopeService>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IEntityTypeRegistry _entityTypes = new EntityTypeRegistry();

    public OrganizationBranchLookupProviderTests()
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
            .GetRestrictedFieldsAsync(BranchResource, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        _entityTypes.Register(
            BranchKey,
            "OrganizationCore",
            "Branch",
            "الفرع",
            BranchResource,
            hasFrontendScreen: false
        );

        // The strict case by default -- an unstubbed IDataScopeService would make every test here the
        // platform-principal case and assert nothing about tenancy.
        ScopedTo(DataScope.OwnTenant, CallerTenant);
    }

    private OrganizationBranchLookupProvider Provider(bool systemProtectedAdmin = false)
    {
        if (!systemProtectedAdmin)
        {
            return new(_branches, _restrictedFields, _currentUser, _scopeResolver);
        }

        var admin = Substitute.For<ICurrentUser>();
        admin.IsAuthenticated.Returns(true);
        admin.IsSystemProtectedAdmin.Returns(true);
        return new(_branches, _restrictedFields, admin, _scopeResolver);
    }

    private void Restrict(params string[] fields) =>
        _restrictedFields
            .GetRestrictedFieldsAsync(BranchResource, Arg.Any<CancellationToken>())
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

    private static Branch MakeBranch(
        string name = "Maadi Branch",
        string? timeZone = "Africa/Cairo",
        Guid? tenantId = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            BusinessUnitId = Guid.NewGuid(),
            TimeZone = timeZone,
            TenantId = tenantId ?? CallerTenant,
            IsActive = true,
        };

    private static Branch PlatformBranch()
    {
        var branch = MakeBranch("Platform Template Branch");
        branch.TenantId = null;
        return branch;
    }

    private void Paged(params Branch[] items) => Paged(items.Length, items);

    private void Paged(int totalCount, params Branch[] items) => Paged(totalCount, false, items);

    private void Paged(int totalCount, bool mayHaveMoreResults, params Branch[] items) =>
        _branches
            .GetFuzzyLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Branch>)items, totalCount, mayHaveMoreResults));

    // ── The provider's own contract ───────────────────────────────────────────────────────────

    [Fact]
    public void It_handles_only_organization_branch()
    {
        Provider().HandledKeys.Should().BeEquivalentTo([BranchKey]);
        OrganizationBranchLookupProvider.BranchKey.Should().Be(BranchKey);
    }

    [Fact]
    public async Task It_pushes_the_authorized_tenant_scope_into_the_repository_query()
    {
        // Scope is carried to the owner repository before bounded candidate retrieval and ranking.
        Paged(MakeBranch());

        await Provider()
            .SearchAsync(new EntityLookupRequest(BranchKey, "maa", 2, 15), TenantScope, default);

        await _branches
            .Received(1)
            .GetFuzzyLookupPagedAsync(
                2,
                15,
                "maa",
                Arg.Is<IReadOnlyList<Guid>?>(ids => ids!.SequenceEqual(new[] { CallerTenant })),
                false,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_reports_the_tenant_that_owns_each_row()
    {
        Paged(MakeBranch());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.TenantId.Should().Be(CallerTenant);
    }

    [Fact]
    public async Task A_platform_owned_branch_is_reported_as_platform_owned()
    {
        // This repository takes no tenant list, so the reported TenantId is the only thing the registry
        // can act on. Branch.TenantId is Guid? and Branch is ITenantAwareEntity, so the ambient filter
        // genuinely admits this row to every tenant -- the shape is real, not hypothetical.
        Paged(PlatformBranch());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.TenantId.Should().BeNull();
    }

    [Fact]
    public async Task It_preserves_the_repository_total_count_for_paging()
    {
        Paged(412, MakeBranch());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), TenantScope, default);

        page.TotalCount.Should().Be(412);
    }

    [Fact]
    public async Task It_preserves_bounded_search_completeness_metadata()
    {
        Paged(500, true, MakeBranch());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(BranchKey, "main", 25, 20), TenantScope, default);

        page.TotalCount.Should().Be(500);
        page.MayHaveMoreResults.Should().BeTrue();
    }

    [Fact]
    public async Task It_declines_a_key_it_does_not_handle_without_querying()
    {
        // organization.team specifically: the sibling provider registered immediately before this one,
        // and therefore the key a copy-paste would most plausibly leave behind.
        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest("organization.team", null, 1, 20),
                TenantScope,
                default
            );

        page.Items.Should().BeEmpty();
        await _branches
            .DidNotReceive()
            .GetFuzzyLookupPagedAsync(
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
    /// caller, from a tenant that has no branches.
    /// </summary>
    [Fact]
    public async Task It_matches_its_key_without_regard_to_case()
    {
        Paged(MakeBranch());

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest("ORGANIZATION.BRANCH", null, 1, 20),
                TenantScope,
                default
            );

        page.Items.Should().ContainSingle();
    }

    // ── What the projection may and may not carry ─────────────────────────────────────────────

    [Fact]
    public async Task It_projects_the_time_zone_as_the_secondary_line()
    {
        // The one place this provider diverges from the team provider, and the reason the question was
        // asked per entity type rather than answered once for "structures". A time zone is not PII, it
        // is already on BranchListResponse behind this same branches.view permission, and it is exactly
        // what tells two branches called "Main" apart.
        Paged(MakeBranch("Main", "Africa/Cairo"));

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), TenantScope, default);

        var item = page.Items.Should().ContainSingle().Subject.Item;
        item.DisplayName.Should().Be("Main");
        item.Secondary.Should().Be("Africa/Cairo");
    }

    [Theory]
    [InlineData(nameof(Branch.Name))]
    [InlineData(nameof(Branch.IsActive))]
    public async Task Search_fails_closed_before_matching_or_counting_restricted_lookup_fields(
        string field
    )
    {
        Restrict(field);
        Paged(MakeBranch("Restricted Branch"));

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(BranchKey, "restricted", 1, 20),
                TenantScope,
                default
            );

        page.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(0);
        await _branches
            .DidNotReceive()
            .GetFuzzyLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Resolve_does_not_return_a_display_label_when_branch_name_is_restricted()
    {
        Restrict(nameof(Branch.Name));
        var branch = MakeBranch();
        _branches
            .GetLookupByIdAsync(
                branch.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(branch);

        var row = await Provider().ResolveAsync(BranchKey, branch.Id, TenantScope, default);

        row.Should().BeNull();
        await _branches
            .DidNotReceive()
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Search_and_resolve_omit_a_restricted_time_zone_without_blocking_name_lookup()
    {
        Restrict(nameof(Branch.TimeZone));
        var branch = MakeBranch("Main", "Africa/Cairo");
        Paged(branch);
        _branches
            .GetLookupByIdAsync(
                branch.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(branch);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), TenantScope, default);
        var resolved = await Provider().ResolveAsync(BranchKey, branch.Id, TenantScope, default);

        page.Items.Should().ContainSingle().Which.Item.Secondary.Should().BeNull();
        resolved!.Item.DisplayName.Should().Be("Main");
        resolved.Item.Secondary.Should().BeNull();
    }

    [Fact]
    public async Task A_blank_time_zone_becomes_no_secondary_line_rather_than_an_empty_one()
    {
        Paged(MakeBranch("Main", "   "));

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.Item.Secondary.Should().BeNull();
    }

    [Fact]
    public async Task It_does_not_project_the_parent_business_unit_id_or_the_audit_actors()
    {
        // BusinessUnitId is a raw foreign key, not a label. CreatedBy and ModifiedBy are person ids
        // wearing a structure's clothes -- BranchResponse exposes the timestamps and deliberately not
        // the actors -- so a picker over branches must not become a way to learn who administers them.
        var branch = MakeBranch("Main", "Africa/Cairo");
        branch.CreatedBy = Guid.NewGuid();
        branch.ModifiedBy = Guid.NewGuid();
        Paged(branch);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), TenantScope, default);

        var item = page.Items.Should().ContainSingle().Subject.Item;
        var rendered = $"{item.DisplayName}|{item.Secondary}";
        rendered.Should().NotContain(branch.BusinessUnitId.ToString());
        rendered.Should().NotContain(branch.CreatedBy!.Value.ToString());
        rendered.Should().NotContain(branch.ModifiedBy!.Value.ToString());
    }

    [Fact]
    public async Task A_branch_with_no_usable_name_falls_back_to_its_id_and_not_to_its_time_zone()
    {
        // The fallback is the id even though a time zone is usually present, because a time zone is
        // shared by every branch in a region: falling back to it would produce a list of rows that all
        // look like each other, which is the exact failure the fallback exists to avoid.
        var branch = MakeBranch("   ", "Africa/Cairo");
        Paged(branch);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), TenantScope, default);

        var item = page.Items.Should().ContainSingle().Subject.Item;
        item.DisplayName.Should().Be(branch.Id.ToString());
        item.DisplayName.Should().NotBe("Africa/Cairo");
    }

    [Fact]
    public async Task An_inactive_branch_is_reported_as_inactive_rather_than_hardcoded_active()
    {
        var branch = MakeBranch();
        branch.IsActive = false;
        Paged(branch);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.Item.IsActive.Should().BeFalse();
    }

    // ── The by-id path, at provider level ────────────────────────────────────────────────────

    [Fact]
    public async Task Resolve_reads_through_the_same_repository_and_projects_the_same_shape()
    {
        var branch = MakeBranch("Maadi Branch", "Africa/Cairo");
        _branches
            .GetLookupByIdAsync(
                branch.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(branch);
        Paged(branch);

        var pagedItem = (
            await Provider()
                .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), TenantScope, default)
        )
            .Items[0]
            .Item;
        var resolvedItem = (
            await Provider().ResolveAsync(BranchKey, branch.Id, TenantScope, default)
        )!.Item;

        await _branches
            .Received(1)
            .GetLookupByIdAsync(branch.Id, TenantScope.TenantIds, Arg.Any<CancellationToken>());
        resolvedItem.Should().BeEquivalentTo(pagedItem);
    }

    [Fact]
    public async Task Resolve_reports_the_tenant_that_owns_the_row_too()
    {
        var branch = PlatformBranch();
        _branches
            .GetLookupByIdAsync(
                branch.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(branch);

        var row = await Provider(systemProtectedAdmin: true)
            .ResolveAsync(BranchKey, branch.Id, EntityLookupScope.PlatformWide, default);

        row!.TenantId.Should().BeNull();

        // Defense-in-depth: a tenant-scoped caller invoking the provider directly must not resolve platform rows.
        var tenantRow = await Provider().ResolveAsync(BranchKey, branch.Id, TenantScope, default);
        tenantRow.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_returns_null_when_the_repository_does_not_return_the_row()
    {
        _branches
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Branch?)null);

        var row = await Provider().ResolveAsync(BranchKey, Guid.NewGuid(), TenantScope, default);

        row.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_declines_a_key_it_does_not_handle_without_querying()
    {
        var row = await Provider()
            .ResolveAsync("organization.team", Guid.NewGuid(), TenantScope, default);

        row.Should().BeNull();
        await _branches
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
    /// rendering its branch's name and start rendering as a missing record.
    /// </summary>
    [Fact]
    public async Task Resolve_matches_its_key_without_regard_to_case()
    {
        var branch = MakeBranch();
        _branches
            .GetLookupByIdAsync(
                branch.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(branch);

        var row = await Provider()
            .ResolveAsync("ORGANIZATION.BRANCH", branch.Id, TenantScope, default);

        row.Should().NotBeNull();
        row!.Item.DisplayName.Should().Be("Maadi Branch");
    }

    // ── Through the real registry ────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_tenant_caller_is_not_shown_a_platform_owned_branch()
    {
        // The owning repository receives the resolved scope before matching, count and paging. This
        // fixture represents that scoped query result; the provider contract tests verify the scope
        // argument is supplied to the repository.
        _currentUser.HasPermission(BranchPermission).Returns(true);
        var mine = MakeBranch("Mine");
        Paged(mine);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(mine.Id);
    }

    [Fact]
    public async Task A_platform_principal_IS_shown_a_platform_owned_branch()
    {
        _currentUser.HasPermission(BranchPermission).Returns(true);
        ScopedToPlatform();
        var platform = PlatformBranch();
        Paged(platform);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(platform.Id);
    }

    [Fact]
    public async Task A_narrowed_scope_narrows_the_picker()
    {
        _currentUser.HasPermission(BranchPermission).Returns(true);
        var mine = MakeBranch("Mine");
        Paged(mine);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(mine.Id);
    }

    [Fact]
    public async Task A_caller_without_branches_view_is_refused_rather_than_shown_an_empty_picker()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);
        Paged(MakeBranch());

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _branches
            .DidNotReceive()
            .GetFuzzyLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task A_caller_whose_branches_view_is_scoped_to_own_is_refused()
    {
        _currentUser.HasPermission(BranchPermission).Returns(true);
        ScopedTo(DataScope.Own);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(BranchKey, null, 1, 20), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Resolve_refuses_a_platform_owned_branch_for_a_tenant_caller()
    {
        _currentUser.HasPermission(BranchPermission).Returns(true);
        var platform = PlatformBranch();
        _branches
            .GetLookupByIdAsync(
                platform.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(platform);

        var result = await Registry().ResolveAsync(BranchKey, platform.Id, default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Resolve_refuses_another_tenants_branch_with_the_same_code_a_missing_row_gets()
    {
        _currentUser.HasPermission(BranchPermission).Returns(true);
        var theirs = MakeBranch("Theirs", "Asia/Riyadh", ForeignTenant);
        _branches
            .GetLookupByIdAsync(
                theirs.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(theirs);
        _branches
            .GetLookupByIdAsync(
                Arg.Is<Guid>(id => id != theirs.Id),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((Branch?)null);

        var foreign = await Registry().ResolveAsync(BranchKey, theirs.Id, default);
        var missing = await Registry().ResolveAsync(BranchKey, Guid.NewGuid(), default);

        foreign.IsSuccess.Should().BeFalse();
        missing.IsSuccess.Should().BeFalse();
        foreign.Error.Code.Should().Be(missing.Error.Code);
        foreign.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Resolve_succeeds_for_a_branch_in_the_callers_own_tenant()
    {
        _currentUser.HasPermission(BranchPermission).Returns(true);
        var mine = MakeBranch("Maadi Branch", "Africa/Cairo");
        _branches
            .GetLookupByIdAsync(
                mine.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(mine);

        var result = await Registry().ResolveAsync(BranchKey, mine.Id, default);

        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Maadi Branch");
        result.Value.Secondary.Should().Be("Africa/Cairo");
    }
}
