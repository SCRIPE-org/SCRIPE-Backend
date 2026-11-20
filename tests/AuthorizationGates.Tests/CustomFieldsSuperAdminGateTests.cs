using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.FieldVersions;
using CustomFields.Application.TypeChange;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Proves the four Super-Admin-only Custom Fields operations refuse a caller who is not a Super
/// Admin. Each of these rewrites or republishes stored data across tenants, so each re-checks
/// authority in its handler rather than trusting the controller attribute alone -- and until now
/// nothing tested that the re-check fires, because every integration-test caller in the codebase
/// reported <c>IsSuperAdmin =&gt; true</c>.
///
/// <para>
/// <b>These are handler-level on purpose.</b> The gate is the first statement in each
/// <c>Handle</c>, ahead of every repository call, so no database is needed to reach it -- which
/// matters here because <c>TestWebApplicationFactory</c> is Testcontainers-backed and cannot run
/// without Docker. Every dependency below is a substitute that is never touched on the refusal
/// path; if a gate were deleted, the handler would fall through into those substitutes and
/// return something other than Forbidden, which is exactly what these assertions catch.
/// </para>
///
/// <para>
/// <b>Each test also pins the positive case.</b> A denial test that only ever asserts refusal
/// cannot distinguish a working guard from a handler that refuses everything, so every scenario
/// below is paired with a Super Admin reaching past the gate. That pairing is what makes the
/// refusal evidence rather than coincidence.
/// </para>
/// </summary>
public sealed class CustomFieldsSuperAdminGateTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    // ── Type change ─────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(ChangeFieldTypeCommandHandler),
        "only a Super Admin may rewrite a field's stored value type across every tenant"
    )]
    public async Task ChangeFieldType_ShouldRefuse_WhenCallerIsNotSuperAdmin()
    {
        // Deliberately over-endowed short of the one thing that matters: this caller holds every
        // custom-field permission there is. Only the Super Admin role is missing, so a refusal
        // can only be the IsSuperAdmin gate and not some incidental lack of authority.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantId)
            .WithPermissions("custom-fields.view", "custom-fields.update", "custom-fields.delete");

        var result = await BuildChangeFieldTypeHandler(caller)
            .Handle(
                new ChangeFieldTypeCommand(Guid.NewGuid().ToString(), CustomFieldValueType.Number),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task ChangeFieldType_ShouldReachPastTheGate_ForASuperAdmin()
    {
        var caller = FakeCurrentUser.SuperAdmin().ForTenant(TenantId);

        var result = await BuildChangeFieldTypeHandler(caller)
            .Handle(
                new ChangeFieldTypeCommand(Guid.NewGuid().ToString(), CustomFieldValueType.Number),
                CancellationToken.None
            );

        // It still fails -- no such field exists behind these substitutes -- but it fails on the
        // NEXT check, which is the whole point: the Super Admin got past the gate.
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().NotBe(ErrorCodes.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RollbackFieldTypeChangeCommandHandler),
        "only a Super Admin may restore stored values from a pre-type-change snapshot"
    )]
    public async Task RollbackFieldTypeChange_ShouldRefuse_WhenCallerIsNotSuperAdmin()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantId)
            .WithPermissions("custom-fields.view", "custom-fields.update", "custom-fields.delete");

        var result = await BuildRollbackHandler(caller)
            .Handle(new RollbackFieldTypeChangeCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task RollbackFieldTypeChange_ShouldReachPastTheGate_ForASuperAdmin()
    {
        var caller = FakeCurrentUser.SuperAdmin().ForTenant(TenantId);

        var result = await BuildRollbackHandler(caller)
            .Handle(new RollbackFieldTypeChangeCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().NotBe(ErrorCodes.Forbidden);
    }

    // ── Field versions ──────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(PublishFieldVersionCommandHandler),
        "only a Super Admin may publish a field version to every tenant reading that field"
    )]
    public async Task PublishFieldVersion_ShouldRefuse_WhenCallerIsNotSuperAdmin()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantId)
            .WithPermissions("custom-fields.view", "custom-fields.update", "custom-fields.delete");

        var result = await BuildPublishHandler(caller)
            .Handle(
                new PublishFieldVersionCommand(Guid.NewGuid().ToString()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task PublishFieldVersion_ShouldReachPastTheGate_ForASuperAdmin()
    {
        var caller = FakeCurrentUser.SuperAdmin().ForTenant(TenantId);

        var result = await BuildPublishHandler(caller)
            .Handle(
                new PublishFieldVersionCommand(Guid.NewGuid().ToString()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().NotBe(ErrorCodes.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateFieldVersionDraftCommandHandler),
        "only a Super Admin may open a new draft version of a field definition"
    )]
    public async Task CreateFieldVersionDraft_ShouldRefuse_WhenCallerIsNotSuperAdmin()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantId)
            .WithPermissions("custom-fields.view", "custom-fields.update", "custom-fields.delete");

        var result = await BuildDraftHandler(caller)
            .Handle(
                new CreateFieldVersionDraftCommand(Guid.NewGuid().ToString()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task CreateFieldVersionDraft_ShouldReachPastTheGate_ForASuperAdmin()
    {
        var caller = FakeCurrentUser.SuperAdmin().ForTenant(TenantId);

        var result = await BuildDraftHandler(caller)
            .Handle(
                new CreateFieldVersionDraftCommand(Guid.NewGuid().ToString()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().NotBe(ErrorCodes.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DiscardFieldVersionDraftCommandHandler),
        "only a Super Admin may abandon a draft carrying every tenant's visibility rules"
    )]
    public async Task DiscardFieldVersionDraft_ShouldRefuse_WhenCallerIsNotSuperAdmin()
    {
        // The same authority the other two verbs of this lifecycle require, and for the same reason:
        // a draft on a platform-owned field was cloned with rules belonging to tenants other than the
        // caller, so discarding it throws away configuration the caller does not own.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantId)
            .WithPermissions("custom-fields.view", "custom-fields.update", "custom-fields.delete");

        var result = await BuildDiscardHandler(caller)
            .Handle(
                new DiscardFieldVersionDraftCommand(Guid.NewGuid().ToString()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task DiscardFieldVersionDraft_ShouldReachPastTheGate_ForASuperAdmin()
    {
        var caller = FakeCurrentUser.SuperAdmin().ForTenant(TenantId);

        var result = await BuildDiscardHandler(caller)
            .Handle(
                new DiscardFieldVersionDraftCommand(Guid.NewGuid().ToString()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().NotBe(ErrorCodes.Forbidden);
    }

    // ── The Super Admin role is not a permission ────────────────────────────────

    [Fact]
    public async Task ChangeFieldType_ShouldStillRefuse_ForACallerHoldingEveryPermissionButNoRole()
    {
        // The distinction production actually draws: HasPermission is a lookup in the permission
        // set and IsSuperAdmin is derived from roles, so no quantity of permissions adds up to a
        // Super Admin. A fake that conflated the two would let this pass and hide the gate.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantId)
            .WithPermissions(
                "custom-fields.view",
                "custom-fields.create",
                "custom-fields.update",
                "custom-fields.delete",
                "custom-fields.publish",
                "tenants.drill_down"
            );

        caller.IsSuperAdmin.Should().BeFalse();

        var result = await BuildChangeFieldTypeHandler(caller)
            .Handle(
                new ChangeFieldTypeCommand(Guid.NewGuid().ToString(), CustomFieldValueType.Number),
                CancellationToken.None
            );

        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    // ── Handler construction ────────────────────────────────────────────────────
    //
    // Every collaborator is a substitute. The gate under test is the first statement in each
    // Handle, so on the refusal path none of them is reached; on the Super Admin path they
    // return their defaults and the handler fails at its next check instead, which is what the
    // paired positive assertions read.

    private ChangeFieldTypeCommandHandler BuildChangeFieldTypeHandler(ICurrentUser caller) =>
        new(
            Substitute.For<ICustomFieldRepository>(),
            Substitute.For<IFieldDefinitionRepository>(),
            Substitute.For<IFieldVersionRepository>(),
            Substitute.For<IEntityFieldValueRepository>(),
            Substitute.For<IEntityFieldValueOptionRepository>(),
            Substitute.For<IFieldValueSnapshotRepository>(),
            Substitute.For<ICustomFieldsUnitOfWork>(),
            _enc,
            caller,
            Substitute.For<IDateTimeProvider>(),
            NullLogger<ChangeFieldTypeCommandHandler>.Instance,
            _l
        );

    private RollbackFieldTypeChangeCommandHandler BuildRollbackHandler(ICurrentUser caller) =>
        new(
            Substitute.For<IFieldValueSnapshotRepository>(),
            Substitute.For<IEntityFieldValueRepository>(),
            Substitute.For<ICustomFieldRepository>(),
            Substitute.For<IFieldDefinitionRepository>(),
            Substitute.For<IFieldVersionRepository>(),
            Substitute.For<ICustomFieldsUnitOfWork>(),
            caller,
            NullLogger<RollbackFieldTypeChangeCommandHandler>.Instance
        );

    private PublishFieldVersionCommandHandler BuildPublishHandler(ICurrentUser caller) =>
        new(
            Substitute.For<ICustomFieldRepository>(),
            Substitute.For<IFieldDefinitionRepository>(),
            Substitute.For<IFieldVersionRepository>(),
            Substitute.For<IFieldVisibilityRuleRepository>(),
            Substitute.For<ICustomFieldsUnitOfWork>(),
            _enc,
            caller,
            Substitute.For<IDateTimeProvider>(),
            NullLogger<PublishFieldVersionCommandHandler>.Instance,
            _l
        );

    private CreateFieldVersionDraftCommandHandler BuildDraftHandler(ICurrentUser caller) =>
        new(
            Substitute.For<ICustomFieldRepository>(),
            Substitute.For<IFieldDefinitionRepository>(),
            Substitute.For<IFieldVersionRepository>(),
            Substitute.For<IFieldOptionRepository>(),
            Substitute.For<IFieldVisibilityRuleRepository>(),
            Substitute.For<ICustomFieldsUnitOfWork>(),
            _enc,
            caller,
            NullLogger<CreateFieldVersionDraftCommandHandler>.Instance,
            _l
        );

    private DiscardFieldVersionDraftCommandHandler BuildDiscardHandler(ICurrentUser caller) =>
        new(
            Substitute.For<ICustomFieldRepository>(),
            Substitute.For<IFieldDefinitionRepository>(),
            Substitute.For<IFieldVersionRepository>(),
            Substitute.For<IFieldOptionRepository>(),
            Substitute.For<IFieldVisibilityRuleRepository>(),
            Substitute.For<ICustomFieldsUnitOfWork>(),
            _enc,
            caller,
            NullLogger<DiscardFieldVersionDraftCommandHandler>.Instance,
            _l
        );
}
