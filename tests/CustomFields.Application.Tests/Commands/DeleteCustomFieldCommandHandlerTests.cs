using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Services;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

public sealed class DeleteCustomFieldCommandHandlerTests
{
    /// <summary>
    /// Grants the definition permissions the handler now re-checks server-side. See PermittedUser in
    /// the drift tests for why this became necessary and why it grants only these two.
    /// </summary>
    private void GrantDefinitionPermissions()
    {
        _currentUser.HasPermission("custom-fields.update").Returns(true);
        _currentUser.HasPermission("custom-fields.delete").Returns(true);
    }

    private readonly ICustomFieldRepository _repository = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _fieldDefinitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    /// <summary>
    /// Wave 6 row 6.3's deletion gate. Substituted to report NO stored values by default, so every
    /// pre-existing test in this file keeps exercising the path it was written for -- the gate is a
    /// refusal only when values exist, and these tests are about the delete itself.
    /// </summary>
    private readonly IFieldUsageProbe _usage = Substitute.For<IFieldUsageProbe>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly DeleteCustomFieldCommandHandler _handler;

    public DeleteCustomFieldCommandHandlerTests()
    {
        _usage
            .ProbeCallerScopedAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>())
            .Returns(EmptySnapshot(isPlatformOwned: false, platformWide: false));
        _usage
            .ProbePlatformWideAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>())
            .Returns(EmptySnapshot(isPlatformOwned: true, platformWide: true));

        _handler = new DeleteCustomFieldCommandHandler(
            _repository,
            _fieldDefinitions,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _usage,
            _l
        );
    }

    private static FieldUsageSnapshot EmptySnapshot(bool isPlatformOwned, bool platformWide) =>
        new(
            0,
            Array.Empty<FieldUsageByEntityType>(),
            0,
            isPlatformOwned,
            platformWide,
            platformWide ? 0 : null
        );

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsDeletedSuccessfully()
    {
        var tenantId = Guid.NewGuid();
        var command = new DeleteCustomFieldCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = tenantId };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _currentUser.TenantId.Returns(tenantId);
        GrantDefinitionPermissions();

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(existingEntity);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // The permission guard now runs before the lookup, so this test must hold it to reach the
        // NotFound it is actually asserting.
        GrantDefinitionPermissions();

        var command = new DeleteCustomFieldCommand("invalid-id");
        _idEncryption.TryDecrypt(command.Id).Returns((Guid?)null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // The permission guard now runs before the lookup, so this test must hold it to reach the
        // NotFound it is actually asserting.
        GrantDefinitionPermissions();

        var command = new DeleteCustomFieldCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTenantPrincipalTriesToDeleteSystemLevelField()
    {
        // P1 ownership guard: a tenant admin must not be able to delete TenantId=null
        // (system-level) fields that the global query filter exposes to every tenant.
        var tenantId = Guid.NewGuid();
        var command = new DeleteCustomFieldCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var systemField = new Entity { Id = decryptedGuid, TenantId = null };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(systemField);
        _currentUser.TenantId.Returns((Guid?)tenantId); // tenant-scoped principal
        GrantDefinitionPermissions();
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowSystemPrincipalToDeleteSystemLevelField()
    {
        // System principals (no TenantId) are permitted to manage global definitions.
        var command = new DeleteCustomFieldCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var systemField = new Entity { Id = decryptedGuid, TenantId = null };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(systemField);
        _currentUser.TenantId.Returns((Guid?)null); // system principal
        _currentUser.IsSuperAdmin.Returns(true);
        GrantDefinitionPermissions();

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(systemField);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSoftDeleteFieldDefinitionTwin_WhenTwinExists()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "communication.message-template",
            Key = "priority",
            LabelEn = "Priority",
            ValueType = CustomFieldValueType.Text,
        };
        var twin = new FieldDefinition
        {
            Id = customField.Id,
            TenantId = _tenantId,
            EntityTypeKey = customField.EntityTypeKey,
            StableKey = customField.Key,
            LabelEn = customField.LabelEn,
            Status = FieldDefinitionStatus.Published,
        };
        // NOTE: TryDecrypt is stubbed directly against the decrypted id (rather than
        // chaining through a configured Encrypt(...) return value) -- Encrypt is never
        // otherwise used by this handler, and stubbing TryDecrypt for any input string
        // is sufficient to route the command's (unconfigured) encrypted id back to
        // customField.Id.
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var result = await _handler.Handle(
            new DeleteCustomFieldCommand(_idEncryption.Encrypt(customField.Id)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(customField);
        _fieldDefinitions.Received(1).SoftDeleteWithConcurrencyToken(twin);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenNoTwinExists()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "communication.message-template",
            Key = "priority",
            LabelEn = "Priority",
            ValueType = CustomFieldValueType.Text,
        };
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions
            .GetByIdAsync(customField.Id, Arg.Any<CancellationToken>())
            .Returns((FieldDefinition?)null);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var result = await _handler.Handle(
            new DeleteCustomFieldCommand(_idEncryption.Encrypt(customField.Id)),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(customField);
        _fieldDefinitions.DidNotReceiveWithAnyArgs().Delete(default!);
    }

    // -- Wave 6 row 6.3: the deletion gate ------------------------------------------------------
    //
    // A data-integrity refusal, not a privilege check. The delete is SOFT, which is exactly why the
    // gate is needed: the retention job purges the values by database cascade once the window
    // passes, so an accidental delete shows no symptom at the moment it happens and cannot be undone
    // by the time it does.

    private static FieldUsageSnapshot UsedSnapshot(
        int total = 4102,
        int legacy = 0,
        int entityTypes = 3,
        bool platformWide = false
    ) =>
        new(
            TotalValueCount: total,
            ByEntityType: Enumerable
                .Range(0, entityTypes)
                .Select(i => new FieldUsageByEntityType(
                    "type" + i,
                    total / Math.Max(1, entityTypes)
                ))
                .ToArray(),
            LegacyValueCount: legacy,
            IsPlatformOwned: platformWide,
            IsPlatformWideScope: platformWide,
            AffectedTenantCount: platformWide ? 12 : null
        );

    private Entity ArrangeOwnedField(Guid? fieldTenantId, Guid? callerTenantId)
    {
        var id = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            TenantId = fieldTenantId,
            Key = "jersey_size",
        };
        _idEncryption.TryDecrypt("encrypted-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _currentUser.TenantId.Returns(callerTenantId);
        GrantDefinitionPermissions();
        return entity;
    }

    [Fact]
    public async Task Handle_ShouldRefuse_WhenTheDefinitionStillHoldsValues()
    {
        var entity = ArrangeOwnedField(_tenantId, _tenantId);
        _usage.ProbeCallerScopedAsync(entity, Arg.Any<CancellationToken>()).Returns(UsedSnapshot());

        var result = await _handler.Handle(
            new DeleteCustomFieldCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.HasDependentChildren);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        // Nothing was staged, and nothing was saved -- a refusal that still marked the entity deleted
        // in the change tracker would destroy the data on the next unrelated save.
        _repository.DidNotReceive().Delete(Arg.Any<Entity>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRefuse_WhenOnlyTheLegacyTableHoldsValues()
    {
        // A definition created before Wave 1's twin backfill can have rows only in CustomFieldValue.
        // A gate reading the new table alone would wave it through.
        var entity = ArrangeOwnedField(_tenantId, _tenantId);
        _usage
            .ProbeCallerScopedAsync(entity, Arg.Any<CancellationToken>())
            .Returns(UsedSnapshot(total: 0, legacy: 5, entityTypes: 0));

        var result = await _handler.Handle(
            new DeleteCustomFieldCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.HasDependentChildren);
    }

    [Fact]
    public async Task Handle_ShouldProceed_WhenForceIsSet()
    {
        var entity = ArrangeOwnedField(_tenantId, _tenantId);
        _usage.ProbeCallerScopedAsync(entity, Arg.Any<CancellationToken>()).Returns(UsedSnapshot());

        var result = await _handler.Handle(
            new DeleteCustomFieldCommand("encrypted-id", Force: true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(entity);
    }

    [Fact]
    public async Task Handle_ShouldNotEvenProbe_WhenForceIsSet()
    {
        // Force means the decision is already made. Counting anyway is a full table scan whose result
        // nothing reads.
        ArrangeOwnedField(_tenantId, _tenantId);

        await _handler.Handle(
            new DeleteCustomFieldCommand("encrypted-id", Force: true),
            CancellationToken.None
        );

        await _usage
            .DidNotReceive()
            .ProbeCallerScopedAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _usage
            .DidNotReceive()
            .ProbePlatformWideAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldProceed_WhenTheDefinitionHoldsNothing()
    {
        var entity = ArrangeOwnedField(_tenantId, _tenantId);

        var result = await _handler.Handle(
            new DeleteCustomFieldCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(entity);
    }

    [Fact]
    public async Task Handle_ShouldCountCrossTenant_ForAPlatformOwnedDefinition()
    {
        // THE CASE THAT MAKES THIS GATE WORTH HAVING. A platform-owned field's VALUES belong to
        // tenants while the definition belongs to nobody, so a caller-scoped count returns roughly
        // zero while thousands of rows exist -- and the gate would wave through the most destructive
        // delete the product offers. Reachable only by a Super Admin: the ownership guard above
        // refuses any tenant principal on a field it does not own.
        var entity = ArrangeOwnedField(fieldTenantId: null, callerTenantId: null);
        _currentUser.IsSuperAdmin.Returns(true);
        _usage
            .ProbePlatformWideAsync(entity, Arg.Any<CancellationToken>())
            .Returns(UsedSnapshot(platformWide: true));

        var result = await _handler.Handle(
            new DeleteCustomFieldCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.HasDependentChildren);
        await _usage.Received(1).ProbePlatformWideAsync(entity, Arg.Any<CancellationToken>());
        await _usage.DidNotReceive().ProbeCallerScopedAsync(entity, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldUseCallerScope_ForATenantOwnedDefinition()
    {
        var entity = ArrangeOwnedField(_tenantId, _tenantId);

        await _handler.Handle(new DeleteCustomFieldCommand("encrypted-id"), CancellationToken.None);

        await _usage.Received(1).ProbeCallerScopedAsync(entity, Arg.Any<CancellationToken>());
        await _usage.DidNotReceive().ProbePlatformWideAsync(entity, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldNotProbe_WhenTheOwnershipGuardAlreadyRefused()
    {
        // Order matters for disclosure, not just for cost: probing first would let a tenant admin
        // learn the value count of another tenant's field before being told it does not exist.
        ArrangeOwnedField(fieldTenantId: Guid.NewGuid(), callerTenantId: _tenantId);

        var result = await _handler.Handle(
            new DeleteCustomFieldCommand("encrypted-id"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _usage
            .DidNotReceive()
            .ProbeCallerScopedAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _usage
            .DidNotReceive()
            .ProbePlatformWideAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldQuoteBothTablesInTheRefusalMessage()
    {
        // The number in the message is what an admin decides on. Reporting only the new table's count
        // for a field whose rows are split across both would understate what the force is about to
        // destroy.
        var entity = ArrangeOwnedField(_tenantId, _tenantId);
        _usage
            .ProbeCallerScopedAsync(entity, Arg.Any<CancellationToken>())
            .Returns(UsedSnapshot(total: 100, legacy: 7, entityTypes: 2));

        await _handler.Handle(new DeleteCustomFieldCommand("encrypted-id"), CancellationToken.None);

        // Discarded because an indexer read is not a statement on its own; the Received
        // assertion is the point, not the value.
        _ = _l.Received(1)[
            "customFields.usage.deleteWouldDestroyValues",
            Arg.Is<object>(o =>
                o.GetType().GetProperty("values")!.GetValue(o)!.Equals(107)
                && o.GetType().GetProperty("entityTypes")!.GetValue(o)!.Equals(2)
            )
        ];
    }

    [Fact]
    public async Task Handle_ShouldRefuse_WhenTheCallerLacksThePermission()
    {
        // The negative case, and the whole reason the guard counts as tested.
        //
        // Mutation testing caught its absence: deleting the permission check outright SURVIVED the
        // suite, because every other test here now grants the permission, so a present guard and an
        // absent one are indistinguishable to them. Granting a permission to make existing tests pass
        // and stopping there leaves the guard decorative -- which is exactly the failure the P-7
        // harness exists to surface, made here while closing a gap P-7 reported.
        var command = new DeleteCustomFieldCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _currentUser.TenantId.Returns((Guid?)null);
        // Deliberately NOT calling GrantDefinitionPermissions().

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }
}
