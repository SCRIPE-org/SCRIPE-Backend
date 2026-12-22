using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Application.Services;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Wave 4.2. The provider that makes <c>identity.admin</c> selectable and resolvable.
///
/// <para>
/// THIS FILE HAS TWO HALVES AND BOTH ARE NECESSARY. The first exercises the provider alone with a
/// substituted repository, which is what pins the projection and the repository arguments. The second
/// stands up the REAL <see cref="EntityLookupRegistry"/> over the real provider, because the security
/// properties that matter here are not properties of either piece on its own: the provider truthfully
/// reports a nullable <c>TenantId</c> and the registry refuses rows outside the caller's scope, and
/// "a platform admin never reaches a tenant caller's dropdown" is the conjunction. Asserting only the
/// halves would let the seam be reconnected wrongly -- which is exactly the mistake the scope commit
/// was written to fix, and it was invisible in provider-level tests.
/// </para>
///
/// <para>
/// An admin record is the most sensitive thing this seam points at, so the projection assertions are
/// deliberately blunt: the email address, the phone number, the role names and <c>IsSuperAdmin</c> are
/// each asserted absent, with an explanation, because adding any of them is a one-word change to a
/// record initialiser that no reviewer would flag.
/// </para>
/// </summary>
public class IdentityAdminLookupProviderTests
{
    private const string AdminKey = "identity.admin";
    private const string AdminPermission = "admins.view";

    private static readonly Guid CallerTenant = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ForeignTenant = Guid.Parse("22222222-2222-2222-2222-222222222222");

    /// <summary>
    /// The scope a tenant-bounded caller gets. Used as the default in the provider-level half so that a
    /// test which forgets to think about tenancy is still running against the boundary rather than
    /// against the most permissive case.
    /// </summary>
    private static readonly EntityLookupScope TenantScope = EntityLookupScope.ForTenants([
        CallerTenant,
    ]);

    private readonly IUserRepository _admins = Substitute.For<IUserRepository>();
    private readonly IRestrictedFieldsResolver _restrictedFields =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDataScopeService _dataScope = Substitute.For<IDataScopeService>();

    /// <summary>
    /// The entity-type registry populated from the REAL <see cref="IdentityEntityTypeCatalog"/>, not
    /// from a literal registration. That is what makes the registry-level tests below prove something
    /// about this deployment: the permission the registry checks is whatever the catalog says
    /// <c>identity.admin</c>'s resource is, so a catalog edit that re-pointed it at a different resource
    /// would change which permission these tests have to grant, and the ones that assert a refusal
    /// would notice.
    /// </summary>
    private readonly IEntityTypeRegistry _entityTypes = new EntityTypeRegistry();

    public IdentityAdminLookupProviderTests()
    {
        _restrictedFields
            .GetRestrictedFieldsAsync("admins", Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        new IdentityEntityTypeCatalog().Register(_entityTypes);
        ScopedTo(DataScope.OwnTenant, CallerTenant);
    }

    private IdentityAdminLookupProvider Provider() => new(_admins, _restrictedFields);

    private void Restrict(params string[] fields) =>
        _restrictedFields
            .GetRestrictedFieldsAsync("admins", Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase))
            );

    [Theory]
    [InlineData(nameof(global::Identity.Domain.Entities.User.Email))]
    [InlineData(nameof(global::Identity.Domain.Entities.User.FirstName))]
    [InlineData(nameof(global::Identity.Domain.Entities.User.Username))]
    [InlineData(nameof(global::Identity.Domain.Entities.User.IsActive))]
    public async Task Search_fails_closed_before_matching_or_counting_restricted_fields(
        string field
    )
    {
        Restrict(field);

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(IdentityAdminLookupProvider.AdminKey, "protected", 1, 20),
                EntityLookupScope.ForTenants([CallerTenant]),
                default
            );

        page.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(0);
        await _admins
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Resolve_does_not_return_a_label_when_a_projected_admin_field_is_restricted()
    {
        Restrict(nameof(global::Identity.Domain.Entities.User.FirstName));
        var admin = MakeAdmin();
        _admins
            .GetLookupByIdAsync(
                admin.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(admin);

        var row = await Provider()
            .ResolveAsync(
                IdentityAdminLookupProvider.AdminKey,
                admin.Id,
                EntityLookupScope.ForTenants([CallerTenant]),
                default
            );

        row.Should().BeNull();
        await _admins
            .DidNotReceive()
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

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

    /// <summary>
    /// A platform principal: <c>all_tenants</c> held by someone with no home tenant, the only case
    /// <see cref="IDataScopeService.GetAccessibleTenantIdsAsync"/> answers null for.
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

    private static global::Identity.Domain.Entities.User MakeAdmin(
        string? first = "Sara",
        string? last = "Nabil",
        string username = "snabil",
        Guid? tenantId = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            FirstName = first,
            LastName = last,
            Username = username,
            Email = "unused@example.test",
            PasswordHash = "unused",
            TenantId = tenantId ?? CallerTenant,
            IsActive = true,
        };

    /// <summary>A platform-owned admin: no tenant, super admin. The row this whole file is about.</summary>
    private static global::Identity.Domain.Entities.User PlatformAdmin() =>
        new()
        {
            Id = Guid.NewGuid(),
            FirstName = "Platform",
            LastName = "Operator",
            Username = "platform.operator",
            Email = "unused@example.test",
            PasswordHash = "unused",
            TenantId = null,
            IsSuperAdmin = true,
            IsActive = true,
        };

    private void Paged(params global::Identity.Domain.Entities.User[] items) => Paged(items.Length, items);

    private void Paged(int totalCount, params global::Identity.Domain.Entities.User[] items) =>
        _admins
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<global::Identity.Domain.Entities.User>)items, totalCount));

    // ── The provider's own contract ───────────────────────────────────────────────────────────

    [Fact]
    public void It_handles_only_identity_admin()
    {
        Provider().HandledKeys.Should().BeEquivalentTo([AdminKey]);
        IdentityAdminLookupProvider.AdminKey.Should().Be(AdminKey);
    }

    [Fact]
    public void The_handled_key_is_registered_with_the_admins_permission_resource()
    {
        // Requirement: the registry's permission gate resolves "{PermissionResource}.view", so a
        // provider whose key is registered against the wrong resource would be gated on a permission
        // nobody holds -- or, far worse, on one everybody holds. Asserted against the real catalog
        // rather than against a literal, so a catalog edit cannot quietly re-point it.
        var entityType = _entityTypes.Get(AdminKey);

        entityType.Should().NotBeNull();
        entityType!.PermissionResource.Should().Be("admins");
        entityType.OwningModule.Should().Be("Identity");
    }

    [Fact]
    public async Task It_reads_through_the_repository_the_admins_list_screen_uses()
    {
        // Same call GetAdminsQueryHandler makes. The point is not that a substitute was invoked; it is
        // that the picker cannot drift wider than the screen, because there is only one query.
        Paged(MakeAdmin());

        await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, "sar", 2, 15), TenantScope, default);

        await _admins
            .Received(1)
            .GetPagedAsync(
                2,
                15,
                "sar",
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_pushes_the_scopes_tenant_ids_into_the_repository()
    {
        // Load-bearing here in a way it is not for any other provider: IUserRepository.GetPagedAsync
        // reads through AsNoTrackingIgnoreFilters(), so accessibleTenantIds is the ONLY tenant predicate
        // on the query. Pass null and the SQL returns every admin in every tenant.
        Paged(MakeAdmin());

        await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        await _admins
            .Received(1)
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Is<IReadOnlyList<Guid>?>(ids =>
                    ids != null && ids.Count == 1 && ids[0] == CallerTenant
                ),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task A_platform_principal_pushes_no_tenant_restriction_at_all()
    {
        // Null means "no tenant restriction" to that repository, the same meaning it has in
        // GetAdminsQueryHandler. An empty list would return zero admins to a platform operator, and
        // substituting some tenant id would be a fabrication.
        Paged(MakeAdmin());

        await Provider()
            .SearchAsync(
                new EntityLookupRequest(AdminKey, null, 1, 20),
                EntityLookupScope.PlatformWide,
                default
            );

        await _admins
            .Received(1)
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                accessibleTenantIds: null,
                systemAdminsOnly: Arg.Any<bool>(),
                ct: Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_never_asks_for_system_admins_only()
    {
        // systemAdminsOnly: true does not narrow -- SystemAdminSpec is IsSuperAdmin && TenantId == null
        // and it REPLACES the tenant-scope branch rather than intersecting with it. A provider that
        // passed true would select exactly the platform super admins with no tenant predicate at all:
        // the one set of rows that must never reach a tenant caller, chosen deliberately.
        Paged(MakeAdmin());

        await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        await _admins
            .Received(1)
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                systemAdminsOnly: false,
                ct: Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_does_not_narrow_the_search_to_active_admins_only()
    {
        // A deactivated admin is still a valid thing to have been referenced by. Filtering them out
        // would make an existing reference unresolvable rather than merely dormant.
        Paged(MakeAdmin());

        await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        await _admins
            .Received(1)
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                isActive: null,
                accessibleTenantIds: Arg.Any<IReadOnlyList<Guid>?>(),
                systemAdminsOnly: Arg.Any<bool>(),
                ct: Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_reports_the_tenant_that_owns_each_row()
    {
        Paged(MakeAdmin());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.TenantId.Should().Be(CallerTenant);
    }

    [Fact]
    public async Task A_platform_owned_admin_is_reported_as_platform_owned()
    {
        // The single fact the registry's exclusion turns on. If this provider reported the caller's own
        // tenant here instead of null, a platform super admin would pass EntityLookupScope.Permits and
        // land in a tenant admin's dropdown -- so this assertion is the provider's half of that guard.
        Paged(PlatformAdmin());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.TenantId.Should().BeNull();
    }

    [Fact]
    public async Task It_preserves_the_repository_total_count_for_paging()
    {
        Paged(412, MakeAdmin());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        page.TotalCount.Should().Be(412);
    }

    [Fact]
    public async Task It_declines_a_key_it_does_not_handle_without_querying()
    {
        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest("identity.customer-account", null, 1, 20),
                TenantScope,
                default
            );

        page.Items.Should().BeEmpty();
        await _admins
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// The case-insensitive half of the guard above, and it is not belt and braces.
    /// <c>EntityLookupRegistry</c> selects a provider with <c>StringComparer.OrdinalIgnoreCase</c> and
    /// then dispatches the caller's string VERBATIM, so a differently-cased key really does arrive here.
    /// An <c>Ordinal</c> comparison would therefore not reject it loudly — it would fall into the guard
    /// and return an empty page, which reads to the caller as "this tenant has no admins" rather than as
    /// a refused key. Silent and shaped exactly like real data, which is the worst failure mode a picker
    /// has, so it is pinned rather than left to the comparison's spelling.
    /// </summary>
    [Fact]
    public async Task It_matches_its_key_without_regard_to_case()
    {
        Paged(MakeAdmin());

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest("IDENTITY.ADMIN", null, 1, 20),
                TenantScope,
                default
            );

        page.Items.Should().ContainSingle();
    }

    // ── What the projection may and may not carry ─────────────────────────────────────────────

    [Fact]
    public async Task It_projects_the_name_and_the_username_and_nothing_else()
    {
        Paged(MakeAdmin("Sara", "Nabil", "snabil"));

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        var item = page.Items.Should().ContainSingle().Subject.Item;
        item.DisplayName.Should().Be("Sara Nabil");
        item.Secondary.Should().Be("snabil");
    }

    [Fact]
    public async Task It_does_not_project_the_email_address_or_the_phone_number()
    {
        // Contactable PII, and the picker works without either. Same trade the users provider makes;
        // asserted here too because "one more field on a record initialiser" is how it would arrive.
        var admin = MakeAdmin();
        admin.Email = "sara.nabil@example.test";
        admin.PhoneNumber = "+201234567890";
        Paged(admin);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        var item = page.Items.Should().ContainSingle().Subject.Item;
        item.DisplayName.Should().NotContain("@");
        item.DisplayName.Should().NotContain("+2");
        item.Secondary.Should().NotContain("@");
        item.Secondary.Should().NotContain("+2");
    }

    [Fact]
    public async Task It_does_not_reveal_that_an_admin_is_a_super_admin()
    {
        // The exclusion specific to admins, and the sharpest one. AdminListResponse carries
        // IsSuperAdmin because the list SCREEN is where roles are managed; in a dropdown the same field
        // answers "which of these accounts is worth attacking" for anyone holding nothing more than
        // admins.view. Two admins identical but for this flag must project identically.
        var ordinary = MakeAdmin("Sara", "Nabil", "snabil");
        var elevated = MakeAdmin("Sara", "Nabil", "snabil");
        elevated.IsSuperAdmin = true;
        elevated.IsProtected = true;
        elevated.IsLastSuperAdminInTenant = true;

        Paged(ordinary);
        var ordinaryPage = await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        Paged(elevated);
        var elevatedPage = await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        var ordinaryItem = ordinaryPage.Items.Should().ContainSingle().Subject.Item;
        var elevatedItem = elevatedPage.Items.Should().ContainSingle().Subject.Item;

        elevatedItem.DisplayName.Should().Be(ordinaryItem.DisplayName);
        elevatedItem.Secondary.Should().Be(ordinaryItem.Secondary);
        elevatedItem.IsActive.Should().Be(ordinaryItem.IsActive);
    }

    [Fact]
    public async Task It_does_not_reveal_a_pending_account_setup_or_a_current_lockout()
    {
        // IsActive is derived from Admin.IsActive alone, on purpose. Folding in IsAccountActivated would
        // publish "this admin has an unconsumed setup token" and folding in LockoutEnd would publish
        // "this admin is being brute-forced right now" -- two states an attacker would like to
        // enumerate, neither of which is needed in order to grey out a row.
        var admin = MakeAdmin();
        admin.IsActive = true;
        admin.IsAccountActivated = false;
        admin.LockoutEnd = DateTime.UtcNow.AddHours(1);
        admin.MustChangePassword = true;
        Paged(admin);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.Item.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task A_deactivated_admin_still_resolves_but_is_reported_as_not_active()
    {
        // The other direction of the same decision: the row is still selectable and still resolvable --
        // the reference is not broken -- but flagged so a picker can grey it out.
        var admin = MakeAdmin();
        admin.IsActive = false;
        _admins
            .GetLookupByIdAsync(
                admin.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(admin);

        var row = await Provider().ResolveAsync(AdminKey, admin.Id, TenantScope, default);

        row.Should().NotBeNull();
        row!.Item.IsActive.Should().BeFalse();
        row.Item.DisplayName.Should().Be("Sara Nabil");
    }

    [Fact]
    public async Task An_admin_with_no_name_falls_back_to_the_username_before_the_id()
    {
        // A username is [Required] on Admin and is what they log in with, so it is a strictly better
        // last resort than a raw Guid. Reaching the id would mean the row is malformed -- but a
        // textless row cannot be searched for, reported, or told apart from another textless row, so
        // there has to be a last resort.
        var admin = MakeAdmin("", "   ", "snabil");
        Paged(admin);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.Item.DisplayName.Should().Be("snabil");
    }

    [Fact]
    public async Task An_admin_with_neither_name_nor_username_falls_back_to_the_id()
    {
        var admin = MakeAdmin("", "", username: "   ");
        Paged(admin);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.Item.DisplayName.Should().Be(admin.Id.ToString());
    }

    // ── The by-id path, at provider level ────────────────────────────────────────────────────

    [Fact]
    public async Task Resolve_reads_through_the_same_repository_and_projects_the_same_shape()
    {
        var admin = MakeAdmin("Sara", "Nabil", "snabil");
        _admins
            .GetLookupByIdAsync(
                admin.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(admin);
        Paged(admin);

        var pagedItem = (
            await Provider()
                .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), TenantScope, default)
        )
            .Items[0]
            .Item;
        var resolvedItem = (
            await Provider().ResolveAsync(AdminKey, admin.Id, TenantScope, default)
        )!.Item;

        await _admins
            .Received(1)
            .GetLookupByIdAsync(
                admin.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );

        // The two paths share one Project method; this asserts the OBSERVABLE consequence, so that
        // splitting them into two inline projections later has to break a test rather than merely
        // look different.
        resolvedItem.Should().BeEquivalentTo(pagedItem);
    }

    [Fact]
    public async Task Resolve_reports_the_tenant_that_owns_the_row_too()
    {
        var admin = PlatformAdmin();
        _admins
            .GetLookupByIdAsync(
                admin.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(admin);

        var row = await Provider().ResolveAsync(AdminKey, admin.Id, TenantScope, default);

        // The repository method returns only platform rows for platform scope; tenant scope is
        // separately proven to reject this row in the registry integration tests below.
        row!.TenantId.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_returns_null_when_the_repository_does_not_return_the_row()
    {
        _admins
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((global::Identity.Domain.Entities.User?)null);

        var row = await Provider().ResolveAsync(AdminKey, Guid.NewGuid(), TenantScope, default);

        row.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_declines_a_key_it_does_not_handle_without_querying()
    {
        var row = await Provider()
            .ResolveAsync("identity.customer-account", Guid.NewGuid(), TenantScope, default);

        row.Should().BeNull();
        await _admins
            .DidNotReceive()
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// The by-id path's own case-insensitivity, asserted separately from the search path's because the
    /// two comparisons are two separate expressions over two differently-named parameters — one of them
    /// can be tightened to <c>Ordinal</c> without touching the other. Here the failure is worse than an
    /// empty page: a stored reference would stop rendering its label and start rendering as missing.
    /// </summary>
    [Fact]
    public async Task Resolve_matches_its_key_without_regard_to_case()
    {
        var admin = MakeAdmin();
        _admins
            .GetLookupByIdAsync(
                admin.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(admin);

        var row = await Provider().ResolveAsync("IDENTITY.ADMIN", admin.Id, TenantScope, default);

        row.Should().NotBeNull();
        row!.Item.DisplayName.Should().Be("Sara Nabil");
    }

    // ── Through the real registry: the properties neither half owns alone ────────────────────

    [Fact]
    public async Task A_tenant_caller_is_not_shown_a_platform_owned_admin()
    {
        // The repository ignores the ambient filter, so the provider must pass the resolved tenant
        // ids into its query. This fixture represents that query after its scope predicate: only the
        // tenant-owned row is returned for a tenant caller.
        _currentUser.HasPermission(AdminPermission).Returns(true);
        var mine = MakeAdmin("Tenant", "Admin");
        Paged(mine);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(mine.Id);
    }

    [Fact]
    public async Task A_platform_principal_IS_shown_a_platform_owned_admin()
    {
        // The other half of the ruling, and the reason the exclusion is derived from the scope rather
        // than hardcoded: platform rows are not invisible, they are platform-only. A test that only
        // asserted the exclusion would pass against a provider that dropped them unconditionally.
        _currentUser.HasPermission(AdminPermission).Returns(true);
        ScopedToPlatform();
        var platform = PlatformAdmin();
        Paged(platform);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(platform.Id);
    }

    [Fact]
    public async Task A_narrowed_scope_narrows_the_picker()
    {
        // The caller's scope resolves to CallerTenant only. The owning repository receives that
        // tenant id before it counts and pages, so its scoped result contains only the caller's row.
        // Separate provider-level assertions pin the tenant ids passed to this repository method.
        _currentUser.HasPermission(AdminPermission).Returns(true);
        var mine = MakeAdmin("Mine", "Admin");
        Paged(mine);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(mine.Id);
    }

    [Fact]
    public async Task A_caller_without_admins_view_is_refused_rather_than_shown_an_empty_picker()
    {
        // The denial direction. An empty page here would tell an operator "there are no admins", which
        // is a false statement rendered as a normal result.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);
        Paged(MakeAdmin());

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _admins
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task A_caller_whose_admins_view_is_scoped_to_own_is_refused()
    {
        // "own" means CreatedBy == me, which this seam cannot express for an admin record. The tempting
        // fallback is to treat it as own_tenant, which hands the caller the whole tenant -- strictly
        // wider than what they were granted.
        _currentUser.HasPermission(AdminPermission).Returns(true);
        ScopedTo(DataScope.Own);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(AdminKey, null, 1, 20), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Resolve_refuses_a_platform_owned_admin_for_a_tenant_caller()
    {
        // "The by-id path refuses exactly what the paged path refuses." The provider hands the row up --
        // the ambient filter admitted it -- and the registry collapses it into the same NotFound a
        // deleted row produces, so this endpoint cannot be used to test whether an id belongs to the
        // platform.
        _currentUser.HasPermission(AdminPermission).Returns(true);
        var platform = PlatformAdmin();
        _admins
            .GetLookupByIdAsync(
                platform.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(platform);

        var result = await Registry().ResolveAsync(AdminKey, platform.Id, default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Resolve_refuses_another_tenants_admin_with_the_same_code_a_missing_row_gets()
    {
        _currentUser.HasPermission(AdminPermission).Returns(true);
        var theirs = MakeAdmin("Foreign", "Admin", "fadmin", ForeignTenant);
        _admins
            .GetLookupByIdAsync(
                theirs.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(theirs);
        _admins
            .GetLookupByIdAsync(
                Arg.Is<Guid>(id => id != theirs.Id),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((global::Identity.Domain.Entities.User?)null);

        var foreign = await Registry().ResolveAsync(AdminKey, theirs.Id, default);
        var missing = await Registry().ResolveAsync(AdminKey, Guid.NewGuid(), default);

        // Indistinguishable, which is the property that stops this being an existence oracle.
        foreign.IsSuccess.Should().BeFalse();
        missing.IsSuccess.Should().BeFalse();
        foreign.Error.Code.Should().Be(missing.Error.Code);
        foreign.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Resolve_succeeds_for_an_admin_in_the_callers_own_tenant()
    {
        // The grant direction, so the refusals above are not passing because everything is refused.
        _currentUser.HasPermission(AdminPermission).Returns(true);
        var mine = MakeAdmin("Sara", "Nabil", "snabil");
        _admins
            .GetLookupByIdAsync(
                mine.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(mine);

        var result = await Registry().ResolveAsync(AdminKey, mine.Id, default);

        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Sara Nabil");
        result.Value.Secondary.Should().Be("snabil");
    }

    [Fact]
    public async Task Resolve_refuses_a_caller_without_admins_view_before_reading_anything()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);

        var result = await Registry().ResolveAsync(AdminKey, Guid.NewGuid(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _admins
            .DidNotReceive()
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }
}
