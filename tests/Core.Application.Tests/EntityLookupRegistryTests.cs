using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests;

/// <summary>
/// The registry's whole reason to exist is that a picker over another module's rows is held to the
/// TARGET's read permission, and that every way of failing produces a denial rather than an empty
/// page. Both properties are asserted here; a mutation that turns any denial into
/// <c>PagedResult.Empty</c> must fail one of these tests.
/// </summary>
public class EntityLookupRegistryTests
{
    private const string StaffKey = "hrms.staff-member";
    private const string StaffResource = "staff-members";
    private const string StaffPermission = "staff-members.view";

    private readonly IEntityTypeRegistry _entityTypes = new EntityTypeRegistry();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    public EntityLookupRegistryTests()
    {
        _entityTypes.Register(StaffKey, "Hrms", "Staff Member", "الموظف", StaffResource);
    }

    private EntityLookupRegistry Build(params IEntityLookupProvider[] providers) =>
        new(providers, _entityTypes, _currentUser, NullLogger<EntityLookupRegistry>.Instance);

    private static EntityLookupRequest Request(string key = StaffKey) =>
        new(key, Search: null, Page: 1, PageSize: 20);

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
    }

    [Fact]
    public async Task Holding_an_unrelated_module_permission_does_not_grant_the_lookup()
    {
        // The property in one test: administering custom fields must not confer the ability to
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
        var registry = Build(new FakeProvider("party.person"));

        var result = await registry.SearchAsync(Request(), default);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ModuleDependencyUnavailable);
    }

    // ── The happy path, and that it is the TARGET's permission that opens it ──────────────────

    [Fact]
    public async Task Permitted_caller_reaches_the_provider_that_handles_the_key()
    {
        _currentUser.HasPermission(StaffPermission).Returns(true);
        var wrong = new FakeProvider("party.person");
        var right = new FakeProvider(StaffKey, new EntityLookupItem(Guid.NewGuid(), "Ahmed Ali", "Coach", true));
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

    // ── GetAvailableTypes ────────────────────────────────────────────────────────────────────

    [Fact]
    public void Available_types_exclude_those_the_caller_cannot_view()
    {
        _entityTypes.Register("party.person", "PartyKernel", "Party Person", "الشخص", "party-people");
        _currentUser.HasPermission(StaffPermission).Returns(true);
        _currentUser.HasPermission("party-people.view").Returns(false);
        var registry = Build(new FakeProvider(StaffKey), new FakeProvider("party.person"));

        var available = registry.GetAvailableTypes();

        available.Select(t => t.Key).Should().BeEquivalentTo([StaffKey]);
    }

    [Fact]
    public void Available_types_exclude_those_with_no_live_provider()
    {
        _entityTypes.Register("party.person", "PartyKernel", "Party Person", "الشخص", "party-people");
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(new FakeProvider(StaffKey));

        var available = registry.GetAvailableTypes();

        available.Select(t => t.Key).Should().BeEquivalentTo([StaffKey]);
    }

    // ── ResolveAsync: the by-id path a stored reference renders through ───────────────────────
    //
    // Every denial the paged path has, the single-row path must have too. That is the whole risk this
    // block exists for: a "display-only" read is exactly the kind of endpoint that gets written with
    // one fewer check than the list it mirrors, and the check it loses is the permission one, because
    // its absence still returns plausible data rather than an error anyone notices.

    private static EntityLookupItem Staff(Guid id, string name = "Ahmed Hassan") =>
        new(id, name, "Coach", IsActive: true);

    [Fact]
    public async Task Resolve_returns_the_row_when_registered_permitted_and_present()
    {
        var id = Guid.NewGuid();
        _currentUser.HasPermission(StaffPermission).Returns(true);
        var registry = Build(new FakeProvider(StaffKey, Staff(id)));

        var result = await registry.ResolveAsync(StaffKey, id, default);

        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Ahmed Hassan");
    }

    [Fact]
    public async Task Resolve_refuses_a_caller_without_the_target_view_permission()
    {
        var id = Guid.NewGuid();
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);
        var provider = new FakeProvider(StaffKey, Staff(id));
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
        var registry = Build(new FakeProvider(StaffKey, Staff(id)));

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
        var registry = Build(new FakeProvider(StaffKey, Staff(Guid.NewGuid())));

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
        _entityTypes.Register("party.person", "PartyKernel", "Party Person", "الشخص", "party-people");
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        var registry = Build(new FakeProvider(StaffKey));

        var result = await registry.ResolveAsync("party.person", Guid.NewGuid(), default);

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

    private sealed class FakeProvider : IEntityLookupProvider
    {
        private readonly EntityLookupItem[] _items;

        public FakeProvider(string key, params EntityLookupItem[] items)
        {
            HandledKeys = [key];
            _items = items;
        }

        public IReadOnlyList<string> HandledKeys { get; }
        public int CallCount { get; private set; }
        public int ResolveCallCount { get; private set; }
        public EntityLookupRequest? LastRequest { get; private set; }

        public Task<PagedResult<EntityLookupItem>> SearchAsync(EntityLookupRequest request, CancellationToken ct)
        {
            CallCount++;
            LastRequest = request;
            return Task.FromResult(
                new PagedResult<EntityLookupItem>(_items, _items.Length, request.Page, request.PageSize));
        }

        /// <summary>
        /// Resolves from the SAME <c>_items</c> the paged path serves, so a fake cannot accidentally
        /// let the single-row path see rows the paged path would have filtered out -- which is the
        /// property the real providers achieve by sharing one repository, and the one a fake that kept
        /// a separate resolve set would quietly stop testing.
        /// </summary>
        public Task<EntityLookupItem?> ResolveAsync(string entityTypeKey, Guid entityId, CancellationToken ct)
        {
            ResolveCallCount++;
            return Task.FromResult(_items.FirstOrDefault(i => i.Id == entityId));
        }
    }
}
