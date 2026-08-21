using Core.Application.Abstractions;
using FluentAssertions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Wave 4. The provider that makes <c>identity.user</c> selectable and resolvable, so a stored
/// <c>UserReference</c> can render a name.
///
/// <para>
/// The load-bearing assertions here are the two about what is NOT handled. This provider sits next to
/// <see cref="IdentityEntityExistenceChecker"/>, which answers for four identity keys, and the obvious
/// "keep them in step" instinct is exactly wrong: <c>identity.admin</c> has a nullable TenantId and
/// <c>identity.theme</c> has no tenant scoping at all, so widening <c>HandledKeys</c> to match the
/// checker would make untenanted rows resolvable through a reference. That is a one-line change with
/// no compiler or reviewer signal behind it, which is precisely why it is pinned.
/// </para>
/// </summary>
public class IdentityUserLookupProviderTests
{
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();

    private IdentityUserLookupProvider Provider() => new(_users);

    private static User MakeUser(string? first, string? last, string username = "auser") =>
        new() { Id = Guid.NewGuid(), FirstName = first, LastName = last, Username = username };

    private void Paged(params User[] items) =>
        _users.GetPagedAsync(
                Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(),
                Arg.Any<bool?>(), Arg.Any<IReadOnlyList<Guid>?>(), Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<User>)items, items.Length));

    [Fact]
    public void It_handles_only_identity_user()
    {
        // NOT identity.admin: Admin.TenantId is nullable and a platform super admin has none, so an
        // admin row can sit outside every ambient tenant filter -- the one property a reference target
        // must never have. NOT identity.theme: a shared marketplace catalog row with no tenant scoping
        // whatsoever. NOT identity.user-group: safe, but a group is not a person.
        Provider().HandledKeys.Should().BeEquivalentTo(["identity.user"]);
    }

    [Fact]
    public async Task It_reads_through_the_repository_the_users_list_screen_uses()
    {
        Paged(MakeUser("Sara", "Nabil"));

        await Provider().SearchAsync(
            new EntityLookupRequest(IdentityUserLookupProvider.UserKey, "sar", 2, 15), default);

        await _users.Received(1).GetPagedAsync(
            2, 15, "sar", Arg.Any<bool?>(), Arg.Any<IReadOnlyList<Guid>?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task It_does_not_narrow_the_search_to_active_users_only()
    {
        // A deactivated user is still a valid thing to have been referenced by. Filtering them out
        // would make an existing reference unresolvable rather than merely dormant, which is the
        // difference between "this person has left" and "this record is broken". IsActive on the
        // projection carries that state instead.
        Paged(MakeUser("Sara", "Nabil"));

        await Provider().SearchAsync(
            new EntityLookupRequest(IdentityUserLookupProvider.UserKey, null, 1, 20), default);

        await _users.Received(1).GetPagedAsync(
            Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(),
            isActive: null, accessibleTenantIds: null, ct: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Resolve_reads_through_the_same_repository_and_projects_the_same_shape()
    {
        var user = MakeUser("Sara", "Nabil", "snabil");
        _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var item = await Provider().ResolveAsync(IdentityUserLookupProvider.UserKey, user.Id, default);

        await _users.Received(1).GetByIdAsync(user.Id, Arg.Any<CancellationToken>());
        item.Should().NotBeNull();
        item!.DisplayName.Should().Be("Sara Nabil");
        item.Secondary.Should().Be("snabil");
    }

    [Fact]
    public async Task Resolve_returns_null_when_the_repository_does_not_return_the_row()
    {
        _users.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        var item = await Provider().ResolveAsync(
            IdentityUserLookupProvider.UserKey, Guid.NewGuid(), default);

        item.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_declines_a_key_it_does_not_handle_without_querying()
    {
        // identity.admin specifically, because that is the key someone would plausibly add.
        var item = await Provider().ResolveAsync("identity.admin", Guid.NewGuid(), default);

        item.Should().BeNull();
        await _users.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task It_does_not_project_the_email_address()
    {
        // The secondary line is the username, which disambiguates without publishing a contact
        // address to every holder of users.view.
        var user = MakeUser("Sara", "Nabil", "snabil");
        user.Email = "sara.nabil@example.test";
        _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var item = await Provider().ResolveAsync(IdentityUserLookupProvider.UserKey, user.Id, default);

        item!.DisplayName.Should().NotContain("@");
        item.Secondary.Should().NotContain("@");
    }

    [Fact]
    public async Task A_user_with_no_name_falls_back_to_the_username_before_the_id()
    {
        // Unlike the staff and party providers, which go straight to the id: a username is
        // non-nullable and is what the person logs in with, so it is a strictly better last resort.
        var user = MakeUser("", "   ", "snabil");
        _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var item = await Provider().ResolveAsync(IdentityUserLookupProvider.UserKey, user.Id, default);

        item!.DisplayName.Should().Be("snabil");
    }

    [Fact]
    public async Task A_locked_out_user_resolves_but_is_reported_as_not_active()
    {
        // Still resolvable -- the reference is not broken -- but flagged, so a picker can grey the row
        // out rather than silently offering an account nobody can log into.
        var user = MakeUser("Sara", "Nabil");
        user.LockoutEnd = DateTime.UtcNow.AddHours(1);
        _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var item = await Provider().ResolveAsync(IdentityUserLookupProvider.UserKey, user.Id, default);

        item!.IsActive.Should().BeFalse();
        item.DisplayName.Should().Be("Sara Nabil");
    }
}
