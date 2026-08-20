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
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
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
        public EntityLookupRequest? LastRequest { get; private set; }

        public Task<PagedResult<EntityLookupItem>> SearchAsync(EntityLookupRequest request, CancellationToken ct)
        {
            CallCount++;
            LastRequest = request;
            return Task.FromResult(
                new PagedResult<EntityLookupItem>(_items, _items.Length, request.Page, request.PageSize));
        }
    }
}
