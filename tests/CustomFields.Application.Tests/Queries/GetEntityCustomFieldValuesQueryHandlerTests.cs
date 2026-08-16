using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Queries;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CustomFields.Application.Tests.Queries;

using Entity = CustomFields.Domain.Entities.CustomField;
using ValueEntity = CustomFields.Domain.Entities.CustomFieldValue;
using EntityValueEntity = CustomFields.Domain.Entities.EntityFieldValue;

public sealed class GetEntityCustomFieldValuesQueryHandlerTests
{
    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values = Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues = Substitute.For<IEntityFieldValueRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _existence = Substitute.For<IEntityExistenceRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();

    // Real Microsoft.Extensions.Options.Options.Create(...) wrapping a mutable POCO
    // (not a hand-rolled IOptions<T> fake) -- Options.Create captures this exact
    // object reference, so individual tests can flip _cutoverOptions.Enabled after
    // construction and the handler (which reads _cutoverOptions.Value.Enabled fresh
    // on every Handle call) observes the change. Defaults to Enabled = false, same
    // as the config-absent production default.
    private readonly CustomFieldsCutoverOptions _cutoverOptions = new();
    private readonly GetEntityCustomFieldValuesQueryHandler _handler;

    public GetEntityCustomFieldValuesQueryHandlerTests()
    {
        _handler = new GetEntityCustomFieldValuesQueryHandler(
            _definitions, _values, _entityFieldValues, _entityTypes, _existence, _currentUser, _idEncryption, _l,
            _featureChecker, Options.Create(_cutoverOptions));
    }

    private static EntityTypeItem PartyPersonType() =>
        new("party.person", "PartyKernel", "Party Person", "الشخص", "party-people");

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.Get("bogus.type").Returns((EntityTypeItem?)null);

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("bogus.type", null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenCallerLacksOwnerResourcePermission()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(false);

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", null), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Handle_ShouldReturnDefinitionsOnly_WhenOwnerIdIsNull()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = Guid.NewGuid(), EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Key.Should().Be("shirt_size");
        result.Value[0].Value.Should().BeNull();
        await _values.DidNotReceive().GetByOwnerAsync(
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenOwnerIdIsMalformed()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _idEncryption.TryDecrypt("not-a-real-id").Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "not-a-real-id"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenOwnerRecordDoesNotExistInCallerTenant()
    {
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldMergeStoredValue_WhenOwnerRecordExists()
    {
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _values.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { CustomFieldId = fieldId, ValueText = "M" },
            });
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Value.Should().Be("M");
    }

    [Fact]
    public async Task Handle_ShouldPreferTenantScopedValue_WhenBothGlobalAndTenantScopedRowsExistForSameField()
    {
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        // Both a global (TenantId == null) row and a tenant-scoped row exist for the
        // same CustomFieldId. This is legal: the unique index is on (TenantId,
        // EntityTypeKey, OwnerEntityId, CustomFieldId) and a NULL TenantId doesn't
        // collide with a non-null one, and the global tenant filter
        // (TenantId == null || TenantId == CurrentTenantId) makes both rows visible
        // to this tenant-scoped caller. A bare .ToDictionary(v => v.CustomFieldId)
        // would throw ArgumentException the moment both rows are read together.
        _values.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { CustomFieldId = fieldId, TenantId = null, ValueText = "GLOBAL-DEFAULT" },
                new() { CustomFieldId = fieldId, TenantId = tenantId, ValueText = "M" },
            });
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Value.Should().Be("M");
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WithoutCheckingExistence_WhenPermissionDeniedEvenWithOwnerId()
    {
        var ownerId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(false);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _existence.DidNotReceive().ExistsAsync(
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    // Wave 1 Step 1.4 (D18/D19/D24): read-cutover branch coverage. Only the value
    // source is expected to move between CustomFieldValue (old shape) and
    // EntityFieldValue (new shape) -- definitions always come from CustomField
    // regardless of flag state, so every scenario below reuses the same definition
    // setup and only varies the flag/tenant/value wiring.

    [Fact]
    public async Task Handle_ShouldReadValueFromEntityFieldValue_WhenCutoverFlagEnabled()
    {
        _cutoverOptions.Enabled = true;
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        // Old-shape value deliberately absent/stale to prove the new-shape path is what's read.
        _values.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());
        _entityFieldValues.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<EntityValueEntity>
            {
                new() { Id = Guid.NewGuid(), FieldDefinitionId = fieldId, TenantId = tenantId, ValueText = "from-new-shape" },
            });
        _featureChecker.IsEnabledAsync(tenantId, CustomFieldsCutoverFlags.FlagNameFor("party.person"), Arg.Any<CancellationToken>())
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Value.Should().Be("from-new-shape");
    }

    [Fact]
    public async Task Handle_ShouldReadValueFromCustomFieldValue_WhenCutoverFlagDisabled()
    {
        // Kill switch ON, but the per-entity-type feature flag itself is OFF -- proves
        // the feature-checker gating still works correctly underneath the kill switch,
        // not just that the kill switch alone can force old-shape behavior.
        _cutoverOptions.Enabled = true;
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _values.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { CustomFieldId = fieldId, TenantId = tenantId, ValueText = "from-old-shape" },
            });
        _featureChecker.IsEnabledAsync(tenantId, CustomFieldsCutoverFlags.FlagNameFor("party.person"), Arg.Any<CancellationToken>())
            .Returns(false);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Value.Should().Be("from-old-shape");
        await _entityFieldValues.DidNotReceiveWithAnyArgs().GetByOwnerAsync(default!, default, default);
    }

    [Fact]
    public async Task Handle_ShouldStayOnOldShape_WhenNoAmbientTenant()
    {
        // Kill switch ON and platform/global context -- TenantId is null, no ambient
        // tenant to check the flag against. Proves the tenant-gate still applies
        // correctly even when the kill switch alone would otherwise allow cutover.
        _cutoverOptions.Enabled = true;
        var ownerId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _values.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _featureChecker.DidNotReceiveWithAnyArgs().IsEnabledAsync(default, default!, default);
        await _entityFieldValues.DidNotReceiveWithAnyArgs().GetByOwnerAsync(default!, default, default);
        await _values.Received(1).GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNullValue_WhenCutoverFlagEnabledButNoEntityFieldValueRowForOwner()
    {
        // Cutover on, but the new-shape table has no row yet for this owner/field
        // (e.g. not backfilled, or the value was never set) -- must behave exactly
        // like the old shape's "no row" case: a null value, not an error.
        _cutoverOptions.Enabled = true;
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _entityFieldValues.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<EntityValueEntity>());
        _featureChecker.IsEnabledAsync(tenantId, CustomFieldsCutoverFlags.FlagNameFor("party.person"), Arg.Any<CancellationToken>())
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Value.Should().BeNull();
        await _values.DidNotReceiveWithAnyArgs().GetByOwnerAsync(default!, default, default);
    }

    [Fact]
    public async Task Handle_ShouldStayOnOldShapeWithoutCallingFeatureChecker_WhenKillSwitchDisabled()
    {
        // The load-bearing proof for Finding 1: kill switch OFF (the default), a real
        // ambient tenant, AND the feature checker stubbed to return true (simulating
        // NoOpFeatureChecker/HttpFeatureChecker's fail-open behavior). Must still read
        // old shape, and the feature checker must never even be called -- a fail-open
        // IFeatureChecker literally cannot matter when the kill switch is off.
        _cutoverOptions.Enabled = false;
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _values.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { CustomFieldId = fieldId, TenantId = tenantId, ValueText = "from-old-shape" },
            });
        _featureChecker.IsEnabledAsync(tenantId, CustomFieldsCutoverFlags.FlagNameFor("party.person"), Arg.Any<CancellationToken>())
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Value.Should().Be("from-old-shape");
        await _featureChecker.DidNotReceiveWithAnyArgs().IsEnabledAsync(default, default!, default);
        await _entityFieldValues.DidNotReceiveWithAnyArgs().GetByOwnerAsync(default!, default, default);
    }
}
