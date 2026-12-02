using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests;

/// <summary>
/// Four ways to be refused and exactly one way to be allowed. The reasons are distinguishable to an
/// operator through <see cref="IEntityReadAuthorizer.ExplainAsync"/> and indistinguishable to a
/// caller through <see cref="IEntityReadAuthorizer.CanReadAsync"/>, which is the whole design: a
/// caller who could tell "wrong tenant" from "does not exist" would have an existence oracle for
/// other tenants' records.
/// </summary>
public class EntityReadAuthorizerTests
{
    private const string Key = "hrms.staff-member";
    private const string Permission = "staff-members.view";

    private readonly IEntityTypeRegistry _entityTypes = new EntityTypeRegistry();
    private readonly IEntityExistenceRegistry _existence =
        Substitute.For<IEntityExistenceRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly Guid _id = Guid.NewGuid();

    public EntityReadAuthorizerTests()
    {
        _entityTypes.Register(Key, "Hrms", "Staff Member", "الموظف", "staff-members");

        // A CONCRETE tenant, deliberately. Mutation testing caught that
        // No_tenant_is_supplied_to_the_existence_check was vacuous while this was left at the
        // substitute default: TenantId was already null, so asserting "null was passed" could not
        // tell the correct call apart from one that forwarded the caller's tenant.
        _currentUser.TenantId.Returns(Guid.NewGuid());
    }

    private EntityReadAuthorizer Authorizer() =>
        new(_entityTypes, _existence, _currentUser, NullLogger<EntityReadAuthorizer>.Instance);

    private void Permitted(bool value = true) =>
        _currentUser.HasPermission(Permission).Returns(value);

    private void Resolvable(bool canAnswer = true, bool exists = true)
    {
        _existence.CanAnswerFor(Arg.Any<string>()).Returns(canAnswer);
        _existence
            .ExistsAsync(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(exists);
    }

    // ── The one way through ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Registered_permitted_and_resolvable_is_allowed()
    {
        Permitted();
        Resolvable();

        (await Authorizer().CanReadAsync(Key, _id)).Should().BeTrue();
        (await Authorizer().ExplainAsync(Key, _id)).Should().Be(EntityReadDenialReason.Allowed);
    }

    // ── Four ways to be refused ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("not.registered")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task An_unregistered_or_blank_entity_type_is_refused(string key)
    {
        Permitted();
        Resolvable();

        (await Authorizer().CanReadAsync(key, _id)).Should().BeFalse();
        (await Authorizer().ExplainAsync(key, _id))
            .Should()
            .Be(EntityReadDenialReason.UnknownEntityType);
    }

    [Fact]
    public async Task An_empty_entity_id_is_refused()
    {
        Permitted();
        Resolvable();

        (await Authorizer().CanReadAsync(Key, Guid.Empty)).Should().BeFalse();
    }

    [Fact]
    public async Task A_caller_without_the_targets_view_permission_is_refused_before_any_query()
    {
        Permitted(false);
        Resolvable();

        (await Authorizer().CanReadAsync(Key, _id)).Should().BeFalse();
        (await Authorizer().ExplainAsync(Key, _id))
            .Should()
            .Be(EntityReadDenialReason.MissingPermission);

        // Ordered cheapest-first on purpose: a denied caller must not cost a database round trip.
        await _existence
            .DidNotReceive()
            .ExistsAsync(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Holding_an_unrelated_permission_does_not_open_the_record()
    {
        // Whoever holds the reference is held to the TARGET's permission, never to their own
        // module's. An implementation that checked "any permission" passes everything else and fails
        // here.
        _currentUser.HasPermission("medias.view").Returns(true);
        _currentUser.HasPermission(Permission).Returns(false);
        Resolvable();

        (await Authorizer().CanReadAsync(Key, _id)).Should().BeFalse();
    }

    [Fact]
    public async Task An_entity_type_no_module_can_resolve_is_refused_and_named_as_such()
    {
        // Split deployment: the type is in the shared catalog but the owning module is not composed
        // into this host. Distinguished from a genuine miss so an operator can tell a composition bug
        // from an empty result.
        Permitted();
        Resolvable(canAnswer: false, exists: true);

        (await Authorizer().CanReadAsync(Key, _id)).Should().BeFalse();
        (await Authorizer().ExplainAsync(Key, _id))
            .Should()
            .Be(EntityReadDenialReason.NoCheckerRegistered);
    }

    [Fact]
    public async Task A_missing_or_foreign_tenant_row_is_refused()
    {
        Permitted();
        Resolvable(canAnswer: true, exists: false);

        (await Authorizer().CanReadAsync(Key, _id)).Should().BeFalse();
        (await Authorizer().ExplainAsync(Key, _id))
            .Should()
            .Be(EntityReadDenialReason.NotFoundOrForeignTenant);
    }

    // ── Tenant scoping is the owning module's job ────────────────────────────────────────────

    [Fact]
    public async Task No_tenant_is_supplied_to_the_existence_check()
    {
        // The owning module's own ambient filter is the tenant boundary — the same filter that makes
        // its list endpoint safe. Naming a tenant here would either duplicate that or let a caller
        // choose one.
        Permitted();
        Resolvable();

        await Authorizer().CanReadAsync(Key, _id);

        await _existence
            .Received(1)
            .ExistsAsync(Key, _id, Arg.Is<Guid?>(t => t == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Every_refusal_looks_identical_to_a_caller()
    {
        // Enumeration safety: four distinct internal reasons, one externally visible answer.
        Permitted();

        Resolvable(canAnswer: false);
        var noChecker = await Authorizer().CanReadAsync(Key, _id);

        Resolvable(canAnswer: true, exists: false);
        var noRow = await Authorizer().CanReadAsync(Key, _id);

        Permitted(false);
        Resolvable();
        var noPermission = await Authorizer().CanReadAsync(Key, _id);

        new[] { noChecker, noRow, noPermission }.Should().AllBeEquivalentTo(false);
    }
}
