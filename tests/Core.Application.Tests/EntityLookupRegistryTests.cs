using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests;

/// <summary>
/// The registry's whole reason to exist is that a picker over another module's rows is held to the
/// TARGET's read permission AND to that permission's effective SCOPE, and that every way of failing
/// produces a denial rather than an empty page. All three properties are asserted here; a mutation
/// that turns any denial into <c>PagedResult.Empty</c>, or that drops the scope resolution, or that
/// stops filtering rows against the resolved scope, must fail one of these tests.
///
/// <para>
/// THE DEFAULT POSTURE OF EVERY TEST HERE IS A TENANT-BOUNDED CALLER, set up in the constructor. That
/// is deliberate and load-bearing: an unstubbed <see cref="IDataScopeService"/> returns null from
/// <c>GetAccessibleTenantIdsAsync</c>, which the registry correctly reads as "platform principal, no
/// tenant restriction" — so a test that forgot to stub the scope would silently become the most
/// permissive case and would assert nothing about tenancy. Stubbing the strict case once, centrally,
/// means every test that does not deliberately opt out is running against the boundary.
/// </para>
/// </summary>
public class EntityLookupRegistryTests
{
    private const string StaffKey = "hrms.staff-member";
    private const string StaffResource = "staff-members";
    private const string StaffPermission = "staff-members.view";

    /// <summary>The tenant the caller in these tests belongs to.</summary>
    private static readonly Guid CallerTenant = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <summary>A tenant the caller has nothing to do with.</summary>
    private static readonly Guid ForeignTenant = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly IEntityTypeRegistry _entityTypes = new EntityTypeRegistry();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDataScopeService _dataScope = Substitute.For<IDataScopeService>();

    public EntityLookupRegistryTests()
    {
        _entityTypes.Register(StaffKey, "Hrms", "Staff Member", "الموظف", StaffResource);
        ScopedTo(DataScope.OwnTenant, CallerTenant);
    }

    private EntityLookupRegistry Build(params IEntityLookupProvider[] providers) =>
        new(
            providers,
            _entityTypes,
            _currentUser,
            _dataScope,
            NullLogger<EntityLookupRegistry>.Instance
        );

    private static EntityLookupRequest Request(string key = StaffKey) =>
        new(key, Search: null, Page: 1, PageSize: 20);

    /// <summary>Sets the effective scope and the tenants it resolves to, for every permission.</summary>
    private void ScopedTo(string scope, params Guid[] tenantIds)
    {
        _dataScope
            .GetEffectiveScopeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(scope);
        _dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)tenantIds);
    }

    /// <summary>
    /// A platform principal: <c>all_tenants</c> held by someone with no home tenant, which is the only
    /// case <see cref="IDataScopeService.GetAccessibleTenantIdsAsync"/> answers null for.
    /// </summary>
    private void ScopedToPlatform()
    {
        _dataScope
            .GetEffectiveScopeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(DataScope.AllTenants);
        _dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
    }

    /// <summary>A row owned by the caller's own tenant — the ordinary case.</summary>
    private static EntityLookupRow Owned(EntityLookupItem item) => new(item, CallerTenant);

    /// <summary>A platform-owned row: <c>TenantId == null</c>, which the ambient EF filter admits to every tenant.</summary>
    private static EntityLookupRow Platform(EntityLookupItem item) => new(item, null);

    private static EntityLookupItem Item(string name = "Ahmed Ali", Guid? id = null) =>
        new(id ?? Guid.NewGuid(), name, "Coach", IsActive: true);

    // ── Denials ───────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Unregistered_entity_type_is_refused_not_answered_with_an_empty_page()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(new FakeProvider(StaffKey));

        var result = await registry.SearchAsync(Request("not.a.registered.key"), default);

        result.IsSuccess.Should().BeFalse();
        // UnknownEntityType, not the generic NotFound this asserted before Wave 4. The two paths now
        // share one gate method, and ResolveAsync's contract turns on a caller being able to tell
        // "no such entity type in this deployment" from "no such row" -- so the two cannot both be
        // ErrorCodes.NotFound. Search inherits the sharper code; nothing about the denial changed.
        result.Error.Code.Should().Be(ErrorCodes.UnknownEntityType);
    }

    [Fact]
    public async Task Blank_entity_type_key_is_refused()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(new FakeProvider(StaffKey));

        var result = await registry.SearchAsync(Request("   "), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task Caller_without_the_target_view_permission_is_forbidden()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);
        var provider = new FakeProvider(StaffKey);
        var registry = Build(provider);

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        // The provider must never have been reached: authorization precedes the query, so a denied
        // caller does not cause a database read at all.
        provider.CallCount.Should().Be(0);
        // And not even a scope resolution, which can hit the ScopeGrant table and the tenant
        // hierarchy. The permission check is the cheap gate and it comes first.
        await _dataScope
            .DidNotReceive()
            .GetEffectiveScopeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Holding_an_unrelated_module_permission_does_not_grant_the_lookup()
    {
        // The property in one test: useristering custom fields must not confer the ability to
        // enumerate staff. A registry that checked "any permission", or that checked the CALLING
        // module's resource instead of the TARGET's, would pass every other test and fail here.
        _currentUser.HasPermission("custom-fields.manage").Returns(true);
        _currentUser.HasPermission(StaffPermission).Returns(false);
        var registry = Build(new FakeProvider(StaffKey));

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Registered_type_with_no_provider_reports_the_dependency_not_an_empty_result()
    {
        // Split-deployment: Hrms is registered in the shared catalog but not composed into this
        // host. Answering "0 staff members" would be a false statement that renders as a normal page.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(new FakeProvider("contacts.person"));

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ModuleDependencyUnavailable);
    }

    // ── The happy path, and that it is the TARGET's permission that opens it ──────────────────

    [Fact]
    public async Task Permitted_caller_reaches_the_provider_that_handles_the_key()
    {
        _currentUser.HasPermission(StaffPermission).Returns(true);
        var wrong = new FakeProvider("contacts.person");
        var right = new FakeProvider(StaffKey, Owned(Item("Ahmed Ali")));
        var registry = Build(wrong, right);

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Items.Should().ContainSingle().Which.DisplayName.Should().Be("Ahmed Ali");
        right.CallCount.Should().Be(1);
        wrong.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Provider_resolution_ignores_key_casing()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        _entityTypes.Register("Mixed.Case-Key", "Hrms", "X", "X", StaffResource);
        var provider = new FakeProvider("mixed.case-key");
        var registry = Build(provider);

        var result = await registry.SearchAsync(Request("Mixed.Case-Key"), default);

        result.IsSuccess.Should().BeTrue();
        provider.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task The_request_reaches_the_provider_unaltered()
    {
        // Search text and paging must not be silently rewritten on the way through: a registry that
        // dropped the search term would turn a filtered picker into a full enumeration.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var provider = new FakeProvider(StaffKey);
        var registry = Build(provider);

        await registry.SearchAsync(new EntityLookupRequest(StaffKey, "ahm", 3, 25), default);

        provider.LastRequest!.Search.Should().Be("ahm");
        provider.LastRequest.Page.Should().Be(3);
        provider.LastRequest.PageSize.Should().Be(25);
    }

    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-4, -10, 1, 1)]
    [InlineData(2, 500, 2, 100)]
    public async Task Paging_is_normalized_before_the_provider_query(
        int requestedPage,
        int requestedPageSize,
        int expectedPage,
        int expectedPageSize
    )
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var provider = new FakeProvider(StaffKey);
        var registry = Build(provider);

        var result = await registry.SearchAsync(
            new EntityLookupRequest(StaffKey, "ahm", requestedPage, requestedPageSize),
            default
        );

        result.IsSuccess.Should().BeTrue();
        provider.LastRequest!.Page.Should().Be(expectedPage);
        provider.LastRequest.PageSize.Should().Be(expectedPageSize);
    }

    [Fact]
    public async Task Paging_that_would_overflow_provider_offsets_is_rejected_before_the_query()
    {
        var provider = new FakeProvider(StaffKey);
        var registry = Build(provider);

        var result = await registry.SearchAsync(
            new EntityLookupRequest(StaffKey, null, int.MaxValue, 100),
            default
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        provider.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Search_over_the_shared_length_limit_is_rejected_before_the_provider_query()
    {
        var provider = new FakeProvider(StaffKey);
        var registry = Build(provider);

        var result = await registry.SearchAsync(
            new EntityLookupRequest(
                StaffKey,
                new string('x', EntityLookupRequest.MaxSearchLength + 1),
                1,
                20
            ),
            default
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        provider.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Search_at_the_shared_length_limit_reaches_the_provider()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var provider = new FakeProvider(StaffKey);
        var registry = Build(provider);
        var search = new string('x', EntityLookupRequest.MaxSearchLength);

        var result = await registry.SearchAsync(
            new EntityLookupRequest(StaffKey, search, 1, 20),
            default
        );

        result.IsSuccess.Should().BeTrue();
        provider.LastRequest!.Search.Should().Be(search);
        provider.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task The_provider_total_count_is_preserved_so_paging_is_not_capped()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var provider = new FakeProvider(StaffKey, Owned(Item()))
        {
            TotalCount = 137,
            MayHaveMoreResults = true,
        };
        var registry = Build(provider);

        var result = await registry.SearchAsync(Request(), default);

        result.Value!.TotalCount.Should().Be(137);
        result.Value.MayHaveMoreResults.Should().BeTrue();
    }

    [Fact]
    public async Task A_provider_without_query_level_scope_enforcement_is_not_called()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var provider = new FakeProvider(StaffKey) { EnforcesScopeInSearchQuery = false };
        var registry = Build(provider);

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.LookupScopeUnavailable);
        provider.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task A_provider_without_field_safe_resolution_is_not_called()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var provider = new FakeProvider(StaffKey) { EnforcesFieldVisibilityForResolution = false };
        var registry = Build(provider);

        var result = await registry.ResolveAsync(StaffKey, Guid.NewGuid(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.LookupScopeUnavailable);
        provider.ResolveCallCount.Should().Be(0);
    }

    // ── SCOPE: the gate this seam shipped without ────────────────────────────────────────────
    //
    // Every list handler in Identity resolves its scope through IDataScopeService before querying.
    // The picker did not, so a user whose {resource}.view was narrowed to own_tenant saw the
    // narrowed set on the screen and the ambient set -- which includes platform-owned rows -- through
    // the dropdown. These are the assertions that would have caught that.

    [Fact]
    public async Task The_scope_is_resolved_for_the_TARGET_types_permission_not_the_callers_module()
    {
        // Same property as Holding_an_unrelated_module_permission_does_not_grant_the_lookup, one level
        // deeper: it is not enough to CHECK staff-members.view, the scope that narrows the rows has to
        // be the scope of staff-members.view too. Resolving some other permission's scope would look
        // entirely correct and would apply the wrong boundary.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(new FakeProvider(StaffKey, Owned(Item())));

        await registry.SearchAsync(Request(), default);

        await _dataScope
            .Received(1)
            .GetEffectiveScopeAsync(StaffPermission, Arg.Any<CancellationToken>());
        await _dataScope
            .Received(1)
            .GetAccessibleTenantIdsAsync(StaffPermission, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_out_of_scope_tenant_row_rejects_the_page_without_exposing_its_count()
    {
        // THE BYPASS TEST. The caller holds staff-members.view, so the permission gate opens. Their
        // scope resolves to one tenant. The provider -- reading through a DbSet whose ambient filter is
        // "TenantId == null OR TenantId == CurrentTenantId" -- hands back a row from another tenant as
        // well. Before the scope gate existed, all of it reached the caller.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(
            new FakeProvider(
                StaffKey,
                Owned(Item("Mine")),
                new EntityLookupRow(Item("Someone else's"), ForeignTenant)
            )
            {
                TotalCount = 137,
            }
        );

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.LookupScopeUnavailable);
        result.Error.Message.Should().NotContain("137");
    }

    [Fact]
    public async Task A_platform_row_rejects_the_page_for_a_tenant_caller()
    {
        // The second half of the defect. StaffMember.TenantId and ContactPerson.TenantId are nullable,
        // and BaseDbContext's filter is "TenantId == null OR TenantId == CurrentTenantId" -- its own
        // comment says null rows "will be visible to all". That rule is right for shared CONFIGURATION
        // (a platform-owned custom field is inherited by every tenant) and wrong for a RECORD, which is
        // why the exclusion lives here and not in the filter.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(
            new FakeProvider(
                StaffKey,
                Owned(Item("Tenant staff")),
                Platform(Item("Platform staff"))
            )
        );

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.LookupScopeUnavailable);
    }

    [Fact]
    public async Task A_platform_owned_row_IS_returned_to_a_platform_principal()
    {
        // The other direction, and it has to be asserted too: a fix that simply dropped every
        // null-tenant row everywhere would pass the test above and make platform records
        // unreachable by the platform users who own them.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        ScopedToPlatform();
        var registry = Build(new FakeProvider(StaffKey, Platform(Item("Platform staff"))));

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Items.Select(i => i.DisplayName).Should().BeEquivalentTo(["Platform staff"]);
    }

    [Fact]
    public async Task A_drilled_in_operator_sees_the_context_tenants_rows()
    {
        // Drill-down (X-Tenant-Context, gated behind tenants.drill_down in CurrentUserService) is the
        // one scope IDataScopeService gives top priority, and it must keep working: an operator inside
        // a tenant's context is looking at that tenant's records. Platform-owned rows are not that
        // tenant's records, so they stay out even though the drilled-in principal is a platform user.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        ScopedTo(DataScope.ContextTenant, ForeignTenant);
        var registry = Build(
            new FakeProvider(
                StaffKey,
                new EntityLookupRow(Item("Drilled-into tenant staff"), ForeignTenant)
            )
        );

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeTrue();
        result
            .Value!.Items.Select(i => i.DisplayName)
            .Should()
            .BeEquivalentTo(["Drilled-into tenant staff"]);
    }

    [Fact]
    public async Task A_hierarchy_scope_admits_a_child_tenants_rows()
    {
        // Hierarchy resolves to the caller's tenant plus its descendants, and the predicate must admit
        // both. (The ambient EF filter caps what actually arrives at the caller's own tenant, so this
        // is the seam being no stricter than the scope -- narrower-than-ideal is the ambient filter's
        // doing, and this test pins that the registry is not adding to it.)
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        ScopedTo(DataScope.Hierarchy, CallerTenant, ForeignTenant);
        var registry = Build(
            new FakeProvider(
                StaffKey,
                Owned(Item("Parent tenant staff")),
                new EntityLookupRow(Item("Child tenant staff"), ForeignTenant)
            )
        );

        var result = await registry.SearchAsync(Request(), default);

        result
            .Value!.Items.Select(i => i.DisplayName)
            .Should()
            .BeEquivalentTo(["Parent tenant staff", "Child tenant staff"]);
    }

    [Fact]
    public async Task An_own_scoped_permission_is_refused_rather_than_widened_to_the_tenant()
    {
        // "own" means CreatedBy == me, which this seam cannot express: no provider's repository takes a
        // creator predicate and EntityLookupRow carries no creator. The tempting fallback is to treat
        // it as own_tenant, which hands the caller the WHOLE TENANT -- strictly wider than what they
        // were granted. So it fails closed, and the provider is never called.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        ScopedTo(DataScope.Own, CallerTenant);
        var provider = new FakeProvider(StaffKey, Owned(Item()));
        var registry = Build(provider);

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        provider.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task A_scope_that_resolves_to_no_accessible_tenant_is_refused_not_emptied()
    {
        // Reachable through a permission-scope override or an ad-hoc ScopeGrant naming a scope this
        // deployment cannot satisfy. An empty page here would say "there are no staff members", which
        // is a false statement rendered as a normal result -- the exact failure mode this registry
        // exists to avoid everywhere else.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        ScopedTo(DataScope.OwnTenant);
        var provider = new FakeProvider(StaffKey, Owned(Item()));
        var registry = Build(provider);

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        provider.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task The_resolved_scope_is_handed_to_the_provider_so_it_can_narrow_in_SQL()
    {
        // The registry's own filter is the guarantee; passing the scope down is what lets a provider
        // whose repository accepts a tenant list (ICustomerAccountRepository.GetPagedAsync does) compute an exact
        // page and an exact total instead of having rows removed afterwards.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var provider = new FakeProvider(StaffKey, Owned(Item()));
        var registry = Build(provider);

        await registry.SearchAsync(Request(), default);

        provider.LastScope.Should().NotBeNull();
        provider.LastScope!.TenantIds.Should().BeEquivalentTo([CallerTenant]);
        provider.LastScope.AllowsPlatformRows.Should().BeFalse();
    }

    // ── GetAvailableTypes ────────────────────────────────────────────────────────────────────

    [Fact]
    public void Available_types_exclude_those_the_caller_cannot_view()
    {
        _entityTypes.Register(
            "contacts.person",
            "Contacts",
            "Contact Person",
            "الشخص",
            "person-profiles"
        );
        _currentUser.HasPermission(StaffPermission).Returns(true);
        _currentUser.HasPermission("person-profiles.view").Returns(false);
        var registry = Build(new FakeProvider(StaffKey), new FakeProvider("contacts.person"));

        var available = registry.GetAvailableTypes();

        available.Select(t => t.Key).Should().BeEquivalentTo([StaffKey]);
    }

    [Fact]
    public void Available_types_exclude_those_with_no_live_provider()
    {
        _entityTypes.Register(
            "contacts.person",
            "Contacts",
            "Contact Person",
            "الشخص",
            "person-profiles"
        );
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(new FakeProvider(StaffKey));

        var available = registry.GetAvailableTypes();

        available.Select(t => t.Key).Should().BeEquivalentTo([StaffKey]);
    }

    // ── ResolveAsync: the by-id path a stored reference renders through ───────────────────────
    //
    // Every denial the paged path has, the single-row path must have too. That is the whole risk this
    // block exists for: a "display-only" read is exactly the kind of endpoint that gets written with
    // one fewer check than the list it mirrors, and the check it loses is the one whose absence still
    // returns plausible data rather than an error anyone notices -- which is true of the permission
    // check and equally true of the scope check.

    private static EntityLookupItem Staff(Guid id, string name = "Ahmed Hassan") =>
        new(id, name, "Coach", IsActive: true);

    [Fact]
    public async Task Resolve_returns_the_row_when_registered_permitted_in_scope_and_present()
    {
        var id = Guid.NewGuid();
        _currentUser.HasPermission(StaffPermission).Returns(true);
        var registry = Build(new FakeProvider(StaffKey, Owned(Staff(id))));

        var result = await registry.ResolveAsync(StaffKey, id, default);

        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Ahmed Hassan");
    }

    [Fact]
    public async Task Resolve_refuses_a_caller_without_the_target_view_permission()
    {
        var id = Guid.NewGuid();
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);
        var provider = new FakeProvider(StaffKey, Owned(Staff(id)));
        var registry = Build(provider);

        var result = await registry.ResolveAsync(StaffKey, id, default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        // And never reached the provider: a name is data, so an unpermitted caller must not cause the
        // owning module to be queried for it at all.
        provider.ResolveCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Resolve_does_not_accept_an_unrelated_module_permission()
    {
        // The same property the paged path pins: holding custom-fields.manage must not let you read a
        // staff member's name through a reference you happen to be holding.
        var id = Guid.NewGuid();
        _currentUser.HasPermission("custom-fields.manage").Returns(true);
        _currentUser.HasPermission(StaffPermission).Returns(false);
        var registry = Build(new FakeProvider(StaffKey, Owned(Staff(id))));

        var result = await registry.ResolveAsync(StaffKey, id, default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Resolve_reports_a_vanished_target_as_NotFound_distinctly_from_Forbidden()
    {
        // THE DANGLING-REFERENCE DECISION, pinned. The caller HAS the permission; the row is simply
        // not there any more (deleted, soft-deleted, or another tenant's -- the provider cannot tell,
        // and neither may the caller). This must NOT come back as the same code as the permission
        // denial above, because a UI has to render "record deleted" differently from "no access" and
        // the two have opposite fixes.
        _currentUser.HasPermission(StaffPermission).Returns(true);
        var registry = Build(new FakeProvider(StaffKey, Owned(Staff(Guid.NewGuid()))));

        var result = await registry.ResolveAsync(StaffKey, Guid.NewGuid(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        result.Error.Code.Should().NotBe(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Resolve_refuses_an_unregistered_entity_type_distinctly_from_a_missing_row()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(new FakeProvider(StaffKey));

        var result = await registry.ResolveAsync("not.a.registered.key", Guid.NewGuid(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.UnknownEntityType);
    }

    [Fact]
    public async Task Resolve_reports_a_missing_provider_as_a_dependency_failure_not_a_missing_row()
    {
        // Split deployment: the type is registered and permitted, but the owning module is not
        // composed into this host. Reporting NotFound would tell an operator the record was deleted
        // and send them looking for a data problem that does not exist.
        _entityTypes.Register(
            "contacts.person",
            "Contacts",
            "Contact Person",
            "الشخص",
            "person-profiles"
        );
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(new FakeProvider(StaffKey));

        var result = await registry.ResolveAsync("contacts.person", Guid.NewGuid(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ModuleDependencyUnavailable);
    }

    [Fact]
    public async Task Resolve_refuses_an_empty_id_before_touching_anything()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var provider = new FakeProvider(StaffKey);
        var registry = Build(provider);

        var result = await registry.ResolveAsync(StaffKey, Guid.Empty, default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        provider.ResolveCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Resolve_refuses_a_blank_entity_type_key()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(new FakeProvider(StaffKey));

        var result = await registry.ResolveAsync("   ", Guid.NewGuid(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task Resolve_refuses_an_own_scoped_permission_exactly_as_search_does()
    {
        // The two paths share ResolveGatesAsync precisely so this cannot be true of one and not the
        // other. A single-row read is where a scope check would plausibly be judged unnecessary,
        // because "it is only a display name" -- and a display name is the target module's data.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        ScopedTo(DataScope.Own, CallerTenant);
        var id = Guid.NewGuid();
        var provider = new FakeProvider(StaffKey, Owned(Staff(id)));
        var registry = Build(provider);

        var result = await registry.ResolveAsync(StaffKey, id, default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        provider.ResolveCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Resolve_reports_a_foreign_tenants_row_as_NotFound_not_as_the_row()
    {
        // The row EXISTS and the provider returned it -- a module whose repository ignores query
        // filters somewhere, or a reference stored before a tenant split. The caller must not be able
        // to name it, and must not be able to tell that it exists.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var id = Guid.NewGuid();
        var registry = Build(
            new FakeProvider(
                StaffKey,
                new EntityLookupRow(Staff(id, "Another tenant's coach"), ForeignTenant)
            )
        );

        var result = await registry.ResolveAsync(StaffKey, id, default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Resolve_reports_a_platform_owned_row_as_NotFound_indistinguishably_from_a_deleted_one()
    {
        // The merge that has to hold. If a platform-owned row produced Forbidden, or any code other
        // than the one a deleted row produces, this endpoint would answer "does this id belong to the
        // platform rather than to you?" for anyone holding the target type's view permission.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var id = Guid.NewGuid();
        var registry = Build(new FakeProvider(StaffKey, Platform(Staff(id, "Platform coach"))));

        var platformRow = await registry.ResolveAsync(StaffKey, id, default);
        var missingRow = await registry.ResolveAsync(StaffKey, Guid.NewGuid(), default);

        platformRow.IsSuccess.Should().BeFalse();
        platformRow.Error.Code.Should().Be(ErrorCodes.NotFound);
        // Byte-for-byte the same denial as a row that does not exist at all -- not merely the same
        // code. A different message would be just as good an oracle as a different code.
        platformRow.Error.Code.Should().Be(missingRow.Error.Code);
        platformRow.Error.Message.Should().Be(missingRow.Error.Message);
    }

    [Fact]
    public async Task Resolve_returns_a_platform_owned_row_to_a_platform_principal()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        ScopedToPlatform();
        var id = Guid.NewGuid();
        var registry = Build(new FakeProvider(StaffKey, Platform(Staff(id, "Platform coach"))));

        var result = await registry.ResolveAsync(StaffKey, id, default);

        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Platform coach");
    }

    [Fact]
    public async Task Resolve_hands_the_scope_to_the_provider_too()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var id = Guid.NewGuid();
        var provider = new FakeProvider(StaffKey, Owned(Staff(id)));
        var registry = Build(provider);

        await registry.ResolveAsync(StaffKey, id, default);

        provider.LastScope!.TenantIds.Should().BeEquivalentTo([CallerTenant]);
    }

    private sealed class FakeProvider : IEntityLookupProvider
    {
        private readonly EntityLookupRow[] _rows;

        public FakeProvider(string key, params EntityLookupRow[] rows)
        {
            HandledKeys = [key];
            _rows = rows;
        }

        public IReadOnlyList<string> HandledKeys { get; }
        public bool EnforcesScopeInSearchQuery { get; set; } = true;
        public bool EnforcesFieldVisibilityForResolution { get; set; } = true;
        public int CallCount { get; private set; }
        public int ResolveCallCount { get; private set; }
        public EntityLookupRequest? LastRequest { get; private set; }
        public EntityLookupScope? LastScope { get; private set; }

        /// <summary>
        /// Overridable so a test can pin that the registry preserves the query's total after the
        /// provider has enforced the resolved scope.
        /// </summary>
        public int? TotalCount { get; set; }
        public bool MayHaveMoreResults { get; set; }

        public Task<PagedResult<EntityLookupRow>> SearchAsync(
            EntityLookupRequest request,
            EntityLookupScope scope,
            CancellationToken ct
        )
        {
            CallCount++;
            LastRequest = request;
            LastScope = scope;

            // Deliberately returns every configured row regardless of the scope. This lets tests prove
            // that a provider claiming query-level enforcement is rejected if its returned page
            // contradicts the resolved scope.
            return Task.FromResult(
                new PagedResult<EntityLookupRow>(
                    _rows,
                    TotalCount ?? _rows.Length,
                    request.Page,
                    request.PageSize,
                    MayHaveMoreResults
                )
            );
        }

        /// <summary>
        /// Resolves from the SAME <c>_rows</c> the paged path serves, so a fake cannot accidentally
        /// let the single-row path see rows the paged path would have filtered out -- which is the
        /// property the real providers achieve by sharing one repository, and the one a fake that kept
        /// a separate resolve set would quietly stop testing.
        /// </summary>
        public Task<EntityLookupRow?> ResolveAsync(
            string entityTypeKey,
            Guid entityId,
            EntityLookupScope scope,
            CancellationToken ct
        )
        {
            ResolveCallCount++;
            LastScope = scope;
            return Task.FromResult(_rows.FirstOrDefault(r => r.Item.Id == entityId));
        }
    }
}
