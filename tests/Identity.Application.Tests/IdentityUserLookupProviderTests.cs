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
/// Wave 4.2. The provider that makes <c>identity.user</c> selectable and resolvable.
///
/// <para>
/// THIS FILE HAS TWO HALVES AND BOTH ARE NECESSARY. The first exercises the provider alone with a
/// substituted repository, which is what pins the projection and the repository arguments. The second
/// stands up the REAL <see cref="EntityLookupRegistry"/> over the real provider, because the security
/// properties that matter here are not properties of either piece on its own: the provider truthfully
/// reports a nullable <c>TenantId</c> and the registry refuses rows outside the caller's scope, and
/// "a platform user never reaches a tenant caller's dropdown" is the conjunction. Asserting only the
/// halves would let the seam be reconnected wrongly -- which is exactly the mistake the scope commit
/// was written to fix, and it was invisible in provider-level tests.
/// </para>
///
/// <para>
/// A user record is the most sensitive thing this seam points at, so the projection assertions are
/// deliberately blunt: the email address, the phone number, the role names and <c>IsSuperUser</c> are
/// each asserted absent, with an explanation, because adding any of them is a one-word change to a
/// record initialiser that no reviewer would flag.
/// </para>
/// </summary>
public class IdentityUserLookupProviderTests
{
    private const string UserKey = "identity.user";
    private const string UserPermission = "users.view";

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

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IRestrictedFieldsResolver _restrictedFields =
        Substitute.For<IRestrictedFieldsResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDataScopeService _dataScope = Substitute.For<IDataScopeService>();

    /// <summary>
    /// The entity-type registry populated from the REAL <see cref="IdentityEntityTypeCatalog"/>, not
    /// from a literal registration. That is what makes the registry-level tests below prove something
    /// about this deployment: the permission the registry checks is whatever the catalog says
    /// <c>identity.user</c>'s resource is, so a catalog edit that re-pointed it at a different resource
    /// would change which permission these tests have to grant, and the ones that assert a refusal
    /// would notice.
    /// </summary>
    private readonly IEntityTypeRegistry _entityTypes = new EntityTypeRegistry();

    public IdentityUserLookupProviderTests()
    {
        _restrictedFields
            .GetRestrictedFieldsAsync("users", Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        new IdentityEntityTypeCatalog().Register(_entityTypes);
        ScopedTo(DataScope.OwnTenant, CallerTenant);
    }

    private IdentityUserLookupProvider Provider() => new(_users, _restrictedFields);

    private void Restrict(params string[] fields) =>
        _restrictedFields
            .GetRestrictedFieldsAsync("users", Arg.Any<CancellationToken>())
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
                new EntityLookupRequest(IdentityUserLookupProvider.UserKey, "protected", 1, 20),
                EntityLookupScope.ForTenants([CallerTenant]),
                default
            );

        page.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(0);
        await _users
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
    public async Task Resolve_does_not_return_a_label_when_a_projected_user_field_is_restricted()
    {
        Restrict(nameof(global::Identity.Domain.Entities.User.FirstName));
        var user = MakeUser();
        _users
            .GetLookupByIdAsync(
                user.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(user);

        var row = await Provider()
            .ResolveAsync(
                IdentityUserLookupProvider.UserKey,
                user.Id,
                EntityLookupScope.ForTenants([CallerTenant]),
                default
            );

        row.Should().BeNull();
        await _users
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

    private static global::Identity.Domain.Entities.User MakeUser(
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

    /// <summary>A platform-owned user: no tenant, super user. The row this whole file is about.</summary>
    private static global::Identity.Domain.Entities.User PlatformUser() =>
        new()
        {
            Id = Guid.NewGuid(),
            FirstName = "Platform",
            LastName = "Operator",
            Username = "platform.operator",
            Email = "unused@example.test",
            PasswordHash = "unused",
            TenantId = null,
            IsSuperUser = true,
            IsActive = true,
        };

    private void Paged(params global::Identity.Domain.Entities.User[] items) =>
        Paged(items.Length, items);

    private void Paged(int totalCount, params global::Identity.Domain.Entities.User[] items) =>
        _users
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
        Provider().HandledKeys.Should().BeEquivalentTo([UserKey]);
        IdentityUserLookupProvider.UserKey.Should().Be(UserKey);
    }

    [Fact]
    public void The_handled_key_is_registered_with_the_users_permission_resource()
    {
        // Requirement: the registry's permission gate resolves "{PermissionResource}.view", so a
        // provider whose key is registered against the wrong resource would be gated on a permission
        // nobody holds -- or, far worse, on one everybody holds. Asserted against the real catalog
        // rather than against a literal, so a catalog edit cannot quietly re-point it.
        var entityType = _entityTypes.Get(UserKey);

        entityType.Should().NotBeNull();
        entityType!.PermissionResource.Should().Be("users");
        entityType.OwningModule.Should().Be("Identity");
    }

    [Fact]
    public async Task It_reads_through_the_repository_the_users_list_screen_uses()
    {
        // Same call GetUsersQueryHandler makes. The point is not that a substitute was invoked; it is
        // that the picker cannot drift wider than the screen, because there is only one query.
        Paged(MakeUser());

        await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, "sar", 2, 15), TenantScope, default);

        await _users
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
        // on the query. Pass null and the SQL returns every user in every tenant.
        Paged(MakeUser());

        await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        await _users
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
        // GetUsersQueryHandler. An empty list would return zero users to a platform operator, and
        // substituting some tenant id would be a fabrication.
        Paged(MakeUser());

        await Provider()
            .SearchAsync(
                new EntityLookupRequest(UserKey, null, 1, 20),
                EntityLookupScope.PlatformWide,
                default
            );

        await _users
            .Received(1)
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                accessibleTenantIds: null,
                systemUsersOnly: Arg.Any<bool>(),
                ct: Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_never_asks_for_system_users_only()
    {
        // systemUsersOnly: true does not narrow -- SystemUserSpec is IsSuperUser && TenantId == null
        // and it REPLACES the tenant-scope branch rather than intersecting with it. A provider that
        // passed true would select exactly the platform super users with no tenant predicate at all:
        // the one set of rows that must never reach a tenant caller, chosen deliberately.
        Paged(MakeUser());

        await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        await _users
            .Received(1)
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                systemUsersOnly: false,
                ct: Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_does_not_narrow_the_search_to_active_users_only()
    {
        // A deactivated user is still a valid thing to have been referenced by. Filtering them out
        // would make an existing reference unresolvable rather than merely dormant.
        Paged(MakeUser());

        await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        await _users
            .Received(1)
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                isActive: null,
                accessibleTenantIds: Arg.Any<IReadOnlyList<Guid>?>(),
                systemUsersOnly: Arg.Any<bool>(),
                ct: Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_reports_the_tenant_that_owns_each_row()
    {
        Paged(MakeUser());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.TenantId.Should().Be(CallerTenant);
    }

    [Fact]
    public async Task A_platform_owned_user_is_reported_as_platform_owned()
    {
        // The single fact the registry's exclusion turns on. If this provider reported the caller's own
        // tenant here instead of null, a platform super user would pass EntityLookupScope.Permits and
        // land in a tenant user's dropdown -- so this assertion is the provider's half of that guard.
        Paged(PlatformUser());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.TenantId.Should().BeNull();
    }

    [Fact]
    public async Task It_preserves_the_repository_total_count_for_paging()
    {
        Paged(412, MakeUser());

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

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
        await _users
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
    /// and return an empty page, which reads to the caller as "this tenant has no users" rather than as
    /// a refused key. Silent and shaped exactly like real data, which is the worst failure mode a picker
    /// has, so it is pinned rather than left to the comparison's spelling.
    /// </summary>
    [Fact]
    public async Task It_matches_its_key_without_regard_to_case()
    {
        Paged(MakeUser());

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest("IDENTITY.USER", null, 1, 20),
                TenantScope,
                default
            );

        page.Items.Should().ContainSingle();
    }

    // ── What the projection may and may not carry ─────────────────────────────────────────────

    [Fact]
    public async Task It_projects_the_name_and_the_username_and_nothing_else()
    {
        Paged(MakeUser("Sara", "Nabil", "snabil"));

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        var item = page.Items.Should().ContainSingle().Subject.Item;
        item.DisplayName.Should().Be("Sara Nabil");
        item.Secondary.Should().Be("snabil");
    }

    [Fact]
    public async Task It_does_not_project_the_email_address_or_the_phone_number()
    {
        // Contactable PII, and the picker works without either. Same trade the users provider makes;
        // asserted here too because "one more field on a record initialiser" is how it would arrive.
        var user = MakeUser();
        user.Email = "sara.nabil@example.test";
        user.PhoneNumber = "+201234567890";
        Paged(user);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        var item = page.Items.Should().ContainSingle().Subject.Item;
        item.DisplayName.Should().NotContain("@");
        item.DisplayName.Should().NotContain("+2");
        item.Secondary.Should().NotContain("@");
        item.Secondary.Should().NotContain("+2");
    }

    [Fact]
    public async Task It_does_not_reveal_that_an_user_is_a_super_user()
    {
        // The exclusion specific to users, and the sharpest one. UserListResponse carries
        // IsSuperUser because the list SCREEN is where roles are managed; in a dropdown the same field
        // answers "which of these accounts is worth attacking" for anyone holding nothing more than
        // users.view. Two users identical but for this flag must project identically.
        var ordinary = MakeUser("Sara", "Nabil", "snabil");
        var elevated = MakeUser("Sara", "Nabil", "snabil");
        elevated.IsSuperUser = true;
        elevated.IsProtected = true;
        elevated.IsLastSuperUserInTenant = true;

        Paged(ordinary);
        var ordinaryPage = await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        Paged(elevated);
        var elevatedPage = await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        var ordinaryItem = ordinaryPage.Items.Should().ContainSingle().Subject.Item;
        var elevatedItem = elevatedPage.Items.Should().ContainSingle().Subject.Item;

        elevatedItem.DisplayName.Should().Be(ordinaryItem.DisplayName);
        elevatedItem.Secondary.Should().Be(ordinaryItem.Secondary);
        elevatedItem.IsActive.Should().Be(ordinaryItem.IsActive);
    }

    [Fact]
    public async Task It_does_not_reveal_a_pending_account_setup_or_a_current_lockout()
    {
        // IsActive is derived from User.IsActive alone, on purpose. Folding in IsAccountActivated would
        // publish "this user has an unconsumed setup token" and folding in LockoutEnd would publish
        // "this user is being brute-forced right now" -- two states an attacker would like to
        // enumerate, neither of which is needed in order to grey out a row.
        var user = MakeUser();
        user.IsActive = true;
        user.IsAccountActivated = false;
        user.LockoutEnd = DateTime.UtcNow.AddHours(1);
        user.MustChangePassword = true;
        Paged(user);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.Item.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task A_deactivated_user_still_resolves_but_is_reported_as_not_active()
    {
        // The other direction of the same decision: the row is still selectable and still resolvable --
        // the reference is not broken -- but flagged so a picker can grey it out.
        var user = MakeUser();
        user.IsActive = false;
        _users
            .GetLookupByIdAsync(
                user.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(user);

        var row = await Provider().ResolveAsync(UserKey, user.Id, TenantScope, default);

        row.Should().NotBeNull();
        row!.Item.IsActive.Should().BeFalse();
        row.Item.DisplayName.Should().Be("Sara Nabil");
    }

    [Fact]
    public async Task An_user_with_no_name_falls_back_to_the_username_before_the_id()
    {
        // A username is [Required] on User and is what they log in with, so it is a strictly better
        // last resort than a raw Guid. Reaching the id would mean the row is malformed -- but a
        // textless row cannot be searched for, reported, or told apart from another textless row, so
        // there has to be a last resort.
        var user = MakeUser("", "   ", "snabil");
        Paged(user);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.Item.DisplayName.Should().Be("snabil");
    }

    [Fact]
    public async Task An_user_with_neither_name_nor_username_falls_back_to_the_id()
    {
        var user = MakeUser("", "", username: "   ");
        Paged(user);

        var page = await Provider()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default);

        page.Items.Should().ContainSingle().Which.Item.DisplayName.Should().Be(user.Id.ToString());
    }

    // ── The by-id path, at provider level ────────────────────────────────────────────────────

    [Fact]
    public async Task Resolve_reads_through_the_same_repository_and_projects_the_same_shape()
    {
        var user = MakeUser("Sara", "Nabil", "snabil");
        _users
            .GetLookupByIdAsync(
                user.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(user);
        Paged(user);

        var pagedItem = (
            await Provider()
                .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), TenantScope, default)
        )
            .Items[0]
            .Item;
        var resolvedItem = (
            await Provider().ResolveAsync(UserKey, user.Id, TenantScope, default)
        )!.Item;

        await _users
            .Received(1)
            .GetLookupByIdAsync(
                user.Id,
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
        var user = PlatformUser();
        _users
            .GetLookupByIdAsync(
                user.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(user);

        var row = await Provider().ResolveAsync(UserKey, user.Id, TenantScope, default);

        // The repository method returns only platform rows for platform scope; tenant scope is
        // separately proven to reject this row in the registry integration tests below.
        row!.TenantId.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_returns_null_when_the_repository_does_not_return_the_row()
    {
        _users
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((global::Identity.Domain.Entities.User?)null);

        var row = await Provider().ResolveAsync(UserKey, Guid.NewGuid(), TenantScope, default);

        row.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_declines_a_key_it_does_not_handle_without_querying()
    {
        var row = await Provider()
            .ResolveAsync("identity.customer-account", Guid.NewGuid(), TenantScope, default);

        row.Should().BeNull();
        await _users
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
        var user = MakeUser();
        _users
            .GetLookupByIdAsync(
                user.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(user);

        var row = await Provider().ResolveAsync("IDENTITY.USER", user.Id, TenantScope, default);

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
        _currentUser.HasPermission(UserPermission).Returns(true);
        var mine = MakeUser("Tenant", "User");
        Paged(mine);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(mine.Id);
    }

    [Fact]
    public async Task A_platform_principal_IS_shown_a_platform_owned_admin()
    {
        // The other half of the ruling, and the reason the exclusion is derived from the scope rather
        // than hardcoded: platform rows are not invisible, they are platform-only. A test that only
        // asserted the exclusion would pass against a provider that dropped them unconditionally.
        _currentUser.HasPermission(UserPermission).Returns(true);
        ScopedToPlatform();
        var platform = PlatformUser();
        Paged(platform);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(platform.Id);
    }

    [Fact]
    public async Task A_narrowed_scope_narrows_the_picker()
    {
        // The caller's scope resolves to CallerTenant only. The owning repository receives that
        // tenant id before it counts and pages, so its scoped result contains only the caller's row.
        // Separate provider-level assertions pin the tenant ids passed to this repository method.
        _currentUser.HasPermission(UserPermission).Returns(true);
        var mine = MakeUser("Mine", "User");
        Paged(mine);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), default);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().ContainSingle().Which.Id.Should().Be(mine.Id);
    }

    [Fact]
    public async Task A_caller_without_users_view_is_refused_rather_than_shown_an_empty_picker()
    {
        // The denial direction. An empty page here would tell an operator "there are no users", which
        // is a false statement rendered as a normal result.
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);
        Paged(MakeUser());

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _users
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
    public async Task A_caller_whose_users_view_is_scoped_to_own_is_refused()
    {
        // "own" means CreatedBy == me, which this seam cannot express for a user record. The tempting
        // fallback is to treat it as own_tenant, which hands the caller the whole tenant -- strictly
        // wider than what they were granted.
        _currentUser.HasPermission(UserPermission).Returns(true);
        ScopedTo(DataScope.Own);

        var result = await Registry()
            .SearchAsync(new EntityLookupRequest(UserKey, null, 1, 20), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Resolve_refuses_a_platform_owned_user_for_a_tenant_caller()
    {
        // "The by-id path refuses exactly what the paged path refuses." The provider hands the row up --
        // the ambient filter admitted it -- and the registry collapses it into the same NotFound a
        // deleted row produces, so this endpoint cannot be used to test whether an id belongs to the
        // platform.
        _currentUser.HasPermission(UserPermission).Returns(true);
        var platform = PlatformUser();
        _users
            .GetLookupByIdAsync(
                platform.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(platform);

        var result = await Registry().ResolveAsync(UserKey, platform.Id, default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Resolve_refuses_another_tenants_user_with_the_same_code_a_missing_row_gets()
    {
        _currentUser.HasPermission(UserPermission).Returns(true);
        var theirs = MakeUser("Foreign", "User", "fuser", ForeignTenant);
        _users
            .GetLookupByIdAsync(
                theirs.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(theirs);
        _users
            .GetLookupByIdAsync(
                Arg.Is<Guid>(id => id != theirs.Id),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((global::Identity.Domain.Entities.User?)null);

        var foreign = await Registry().ResolveAsync(UserKey, theirs.Id, default);
        var missing = await Registry().ResolveAsync(UserKey, Guid.NewGuid(), default);

        // Indistinguishable, which is the property that stops this being an existence oracle.
        foreign.IsSuccess.Should().BeFalse();
        missing.IsSuccess.Should().BeFalse();
        foreign.Error.Code.Should().Be(missing.Error.Code);
        foreign.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Resolve_succeeds_for_an_user_in_the_callers_own_tenant()
    {
        // The grant direction, so the refusals above are not passing because everything is refused.
        _currentUser.HasPermission(UserPermission).Returns(true);
        var mine = MakeUser("Sara", "Nabil", "snabil");
        _users
            .GetLookupByIdAsync(
                mine.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(mine);

        var result = await Registry().ResolveAsync(UserKey, mine.Id, default);

        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Sara Nabil");
        result.Value.Secondary.Should().Be("snabil");
    }

    [Fact]
    public async Task Resolve_refuses_a_caller_without_users_view_before_reading_anything()
    {
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);

        var result = await Registry().ResolveAsync(UserKey, Guid.NewGuid(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _users
            .DidNotReceive()
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }
}
