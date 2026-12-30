using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Services;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Wave 4. The provider that makes <c>identity.customer-account</c> selectable and resolvable, so a stored
/// <c>UserReference</c> can render a name.
///
/// <para>
/// The load-bearing assertions here are the two about what is NOT handled. This provider sits next to
/// <see cref="IdentityEntityExistenceChecker"/>, which answers for four identity keys, and the obvious
/// "keep them in step" instinct is exactly wrong: <c>identity.theme</c> has no tenant scoping at all,
/// so widening <c>HandledKeys</c> to match the checker would make untenanted rows resolvable through a
/// reference. That is a one-line change with no compiler or reviewer signal behind it, which is
/// precisely why it is pinned.
/// </para>
///
/// <para>
/// <c>identity.user</c> is a different case as of Wave 4.2 — it IS a lookup target now, served by
/// <see cref="IdentityUserLookupProvider"/> and tested next door. The assertions here that name it
/// still hold and still matter, but they now pin CLASS BOUNDARIES rather than an absent capability:
/// this provider must not answer for users, because its scope handling assumes a non-nullable tenant
/// (<c>User.TenantId</c> is nullable) and its <c>Project</c> reads <c>User</c>'s own properties
/// (<c>Username</c>, <c>IsActive</c>) rather than <c>User</c>'s, and both would be wrong applied to an
/// <c>User</c> even though the two entities' <c>IsActive</c> columns now mean the same thing.
/// </para>
/// </summary>
public class IdentityCustomerAccountLookupProviderTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <summary>
    /// The scope the registry hands down. Unlike the Hrms and Contacts providers, this one PUSHES it
    /// into the repository, because <see cref="ICustomerAccountRepository.GetLookupPagedAsync"/> accepts an
    /// <c>accessibleTenantIds</c> list -- so the page and the total count are computed over the right
    /// set in SQL rather than trimmed afterwards.
    /// </summary>
    private static readonly EntityLookupScope Scope = EntityLookupScope.ForTenants([TenantId]);
    private const string CustomerAccountResource = "customer-accounts";

    private readonly ICustomerAccountRepository _customerAccounts =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IRestrictedFieldsResolver _restrictedFields =
        Substitute.For<IRestrictedFieldsResolver>();

    public IdentityCustomerAccountLookupProviderTests()
    {
        _restrictedFields
            .GetRestrictedFieldsAsync(CustomerAccountResource, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
    }

    private IdentityCustomerAccountLookupProvider Provider() =>
        new(_customerAccounts, _restrictedFields);

    private void Restrict(params string[] fields) =>
        _restrictedFields
            .GetRestrictedFieldsAsync(CustomerAccountResource, Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase))
            );

    private static CustomerAccount MakeCustomerAccount(
        string? first,
        string? last,
        string username = "auser"
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            FirstName = first,
            LastName = last,
            Username = username,
            TenantId = TenantId,
            IsActive = true,
        };

    private void Paged(params CustomerAccount[] items) =>
        _customerAccounts
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<CustomerAccount>)items, items.Length));

    [Theory]
    [InlineData(nameof(CustomerAccount.Email))]
    [InlineData(nameof(CustomerAccount.FirstName))]
    [InlineData(nameof(CustomerAccount.Username))]
    [InlineData(nameof(CustomerAccount.IsActive))]
    public async Task Search_fails_closed_before_matching_or_counting_restricted_fields(
        string field
    )
    {
        Restrict(field);
        Paged(MakeCustomerAccount("Protected", "User"));

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(
                    IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                    "protected",
                    1,
                    20
                ),
                Scope,
                default
            );

        page.Items.Should().BeEmpty();
        page.TotalCount.Should().Be(0);
        await _customerAccounts
            .DidNotReceive()
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Resolve_does_not_return_a_label_when_a_projected_user_field_is_restricted()
    {
        Restrict(nameof(CustomerAccount.FirstName));
        var customerAccount = MakeCustomerAccount("Protected", "User");
        _customerAccounts
            .GetLookupByIdAsync(
                customerAccount.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(customerAccount);

        var row = await Provider()
            .ResolveAsync(
                IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                customerAccount.Id,
                Scope,
                default
            );

        row.Should().BeNull();
        await _customerAccounts
            .DidNotReceive()
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public void It_handles_only_identity_user()
    {
        // NOT identity.user -- which IdentityUserLookupProvider handles instead, because
        // User.TenantId is nullable and this class's scope handling and IsActive derivation both
        // assume otherwise. NOT identity.theme: a shared marketplace catalog row with no tenant
        // scoping whatsoever. NOT identity.user-group: safe, but a group is not a person.
        Provider().HandledKeys.Should().BeEquivalentTo(["identity.customer-account"]);
    }

    [Fact]
    public async Task It_reads_through_the_repository_the_users_list_screen_uses()
    {
        Paged(MakeCustomerAccount("Sara", "Nabil"));

        await Provider()
            .SearchAsync(
                new EntityLookupRequest(
                    IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                    "sar",
                    2,
                    15
                ),
                Scope,
                default
            );

        await _customerAccounts
            .Received(1)
            .GetLookupPagedAsync(
                2,
                15,
                "sar",
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_does_not_narrow_the_search_to_active_users_only()
    {
        // A deactivated user is still a valid thing to have been referenced by. Filtering them out
        // would make an existing reference unresolvable rather than merely dormant, which is the
        // difference between "this person has left" and "this record is broken". IsActive on the
        // projection carries that state instead.
        Paged(MakeCustomerAccount("Sara", "Nabil"));

        await Provider()
            .SearchAsync(
                new EntityLookupRequest(
                    IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                    null,
                    1,
                    20
                ),
                Scope,
                default
            );

        await _customerAccounts
            .Received(1)
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_pushes_the_scopes_tenant_ids_into_the_repository()
    {
        // The repository-level scope protects count and page boundaries. The registry rejects a
        // contradictory out-of-scope page rather than returning its untrusted count.
        Paged(MakeCustomerAccount("Sara", "Nabil"));

        await Provider()
            .SearchAsync(
                new EntityLookupRequest(
                    IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                    null,
                    1,
                    20
                ),
                Scope,
                default
            );

        await _customerAccounts
            .Received(1)
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Is<IReadOnlyList<Guid>?>(ids =>
                    ids != null && ids.Count == 1 && ids[0] == TenantId
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task A_platform_principal_pushes_no_tenant_restriction_at_all()
    {
        // Null is the registry's platform-wide scope token. Users are tenant-owned and cannot be
        // returned from platform scope; the owning repository interprets this as an empty lookup.
        Paged(MakeCustomerAccount("Sara", "Nabil"));

        await Provider()
            .SearchAsync(
                new EntityLookupRequest(
                    IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                    null,
                    1,
                    20
                ),
                EntityLookupScope.PlatformWide,
                default
            );

        await _customerAccounts
            .Received(1)
            .GetLookupPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                accessibleTenantIds: null,
                ct: Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_reports_the_tenant_that_owns_each_row()
    {
        // User.TenantId is non-nullable, so no user row is ever platform-owned -- but the value is
        // still reported rather than hardcoded, because what the registry checks is the row's REAL
        // owner against the caller's tenant list. Hardcoding "not platform-owned" would stop being
        // true the day this provider grows a second key.
        Paged(MakeCustomerAccount("Sara", "Nabil"));

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(
                    IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                    null,
                    1,
                    20
                ),
                Scope,
                default
            );

        page.Items.Should().ContainSingle().Which.TenantId.Should().Be(TenantId);
    }

    [Fact]
    public async Task Resolve_reports_the_tenant_that_owns_the_row_too()
    {
        var customerAccount = MakeCustomerAccount("Sara", "Nabil");
        _customerAccounts
            .GetLookupByIdAsync(
                customerAccount.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(customerAccount);

        var row = await Provider()
            .ResolveAsync(
                IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                customerAccount.Id,
                Scope,
                default
            );

        row!.TenantId.Should().Be(TenantId);
    }

    [Fact]
    public async Task Resolve_reads_through_the_same_repository_and_projects_the_same_shape()
    {
        var customerAccount = MakeCustomerAccount("Sara", "Nabil", "snabil");
        _customerAccounts
            .GetLookupByIdAsync(
                customerAccount.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(customerAccount);

        var item = await Provider()
            .ResolveAsync(
                IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                customerAccount.Id,
                Scope,
                default
            );

        await _customerAccounts
            .Received(1)
            .GetLookupByIdAsync(
                customerAccount.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
        item.Should().NotBeNull();
        item!.Item.DisplayName.Should().Be("Sara Nabil");
        item.Item.Secondary.Should().Be("snabil");
    }

    [Fact]
    public async Task Resolve_returns_null_when_the_repository_does_not_return_the_row()
    {
        _customerAccounts
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((CustomerAccount?)null);

        var item = await Provider()
            .ResolveAsync(
                IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                Guid.NewGuid(),
                Scope,
                default
            );

        item.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_declines_a_key_it_does_not_handle_without_querying()
    {
        // identity.user specifically, because that is the key someone would plausibly add here --
        // and now that a sibling provider really does serve it, the mistake would be silent: the
        // registry would still find an answer, just from whichever provider it asked first.
        var item = await Provider().ResolveAsync("identity.user", Guid.NewGuid(), Scope, default);

        item.Should().BeNull();
        await _customerAccounts
            .DidNotReceive()
            .GetLookupByIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task It_does_not_project_the_email_address()
    {
        // The secondary line is the username, which disambiguates without publishing a contact
        // address to every holder of customer-accounts.view.
        var customerAccount = MakeCustomerAccount("Sara", "Nabil", "snabil");
        customerAccount.Email = "sara.nabil@example.test";
        _customerAccounts
            .GetLookupByIdAsync(
                customerAccount.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(customerAccount);

        var item = await Provider()
            .ResolveAsync(
                IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                customerAccount.Id,
                Scope,
                default
            );

        item!.Item.DisplayName.Should().NotContain("@");
        item.Item.Secondary.Should().NotContain("@");
    }

    [Fact]
    public async Task A_user_with_no_name_falls_back_to_the_username_before_the_id()
    {
        // Unlike the staff and contact providers, which go straight to the id: a username is
        // non-nullable and is what the person logs in with, so it is a strictly better last resort.
        var customerAccount = MakeCustomerAccount("", "   ", "snabil");
        _customerAccounts
            .GetLookupByIdAsync(
                customerAccount.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(customerAccount);

        var item = await Provider()
            .ResolveAsync(
                IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                customerAccount.Id,
                Scope,
                default
            );

        item!.Item.DisplayName.Should().Be("snabil");
    }

    [Fact]
    public async Task An_inactive_user_is_reported_as_inactive_rather_than_hardcoded_active()
    {
        // user.IsActive, the real user-controlled column, not a hardcoded true. Mirrors
        // OrganizationTeamLookupProviderTests' equivalent assertion for the paged path.
        var customerAccount = MakeCustomerAccount("Sara", "Nabil");
        customerAccount.IsActive = false;
        Paged(customerAccount);

        var page = await Provider()
            .SearchAsync(
                new EntityLookupRequest(
                    IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                    null,
                    1,
                    20
                ),
                Scope,
                default
            );

        page.Items.Should().ContainSingle().Which.Item.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task An_inactive_user_is_reported_as_inactive_rather_than_derived_from_lockout()
    {
        // user.IsActive is a real, user-controlled column (SetCustomerAccountActiveCommandHandler,
        // BulkUpdateCustomerAccountsStatusCommandHandler) rendered on the users list screen -- this is what a
        // hardcoded true, or a LockoutEnd-derived value, would silently misreport.
        var customerAccount = MakeCustomerAccount("Sara", "Nabil");
        customerAccount.IsActive = false;
        _customerAccounts
            .GetLookupByIdAsync(
                customerAccount.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(customerAccount);

        var item = await Provider()
            .ResolveAsync(
                IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                customerAccount.Id,
                Scope,
                default
            );

        item!.Item.IsActive.Should().BeFalse();
        item.Item.DisplayName.Should().Be("Sara Nabil");
    }

    [Fact]
    public async Task A_locked_out_but_active_user_still_resolves_as_active()
    {
        // LockoutEnd tracks a transient failed-login lockout, not a user deactivation, and no DTO
        // renders it. Folding it into IsActive would let a picker publish "this account is currently
        // being brute-forced" to anyone holding customer-accounts.view -- the same reasoning
        // IdentityUserLookupProvider applies to User.LockoutEnd.
        var customerAccount = MakeCustomerAccount("Sara", "Nabil");
        customerAccount.LockoutEnd = DateTime.UtcNow.AddHours(1);
        _customerAccounts
            .GetLookupByIdAsync(
                customerAccount.Id,
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(customerAccount);

        var item = await Provider()
            .ResolveAsync(
                IdentityCustomerAccountLookupProvider.CustomerAccountKey,
                customerAccount.Id,
                Scope,
                default
            );

        item!.Item.IsActive.Should().BeTrue();
    }
}
