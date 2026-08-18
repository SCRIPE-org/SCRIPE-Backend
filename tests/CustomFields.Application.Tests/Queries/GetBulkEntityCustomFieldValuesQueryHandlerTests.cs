using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Queries;
using CustomFields.Application.ValueTypes;
using Microsoft.Extensions.Logging.Abstractions;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CustomFields.Application.Tests.Queries;

using Entity = CustomFields.Domain.Entities.CustomField;
using ValueEntity = CustomFields.Domain.Entities.CustomFieldValue;
using EntityValueEntity = CustomFields.Domain.Entities.EntityFieldValue;

public sealed class GetBulkEntityCustomFieldValuesQueryHandlerTests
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
    // as the config-absent production default. Mirrors
    // GetEntityCustomFieldValuesQueryHandlerTests's fixture exactly.
    private readonly CustomFieldsCutoverOptions _cutoverOptions = new();

    // Step 1.4 final-review Fix 2: the code-level entity-type allow-list guard, backed
    // by IEnumerable<IModuleFeatureProvider> (the same source of truth
    // CustomFieldsFeatureProvider itself registers flags through). Defaults to
    // registering "party.person"'s cutover flag so every pre-existing cutover-branch
    // test below (all of which use "party.person") keeps passing unmodified; the one
    // test that needs the OPPOSITE (an unregistered entity type) overrides this.
    // Mirrors GetEntityCustomFieldValuesQueryHandlerTests's fixture exactly.
    private readonly IModuleFeatureProvider _featureProvider = Substitute.For<IModuleFeatureProvider>();

    // Real registry + real handlers (not mocked): mirrors
    // SaveEntityCustomFieldValuesCommandHandlerTests's own fixture -- this file's
    // whole point (Task 8, Wave 2 Step 2.1) is verifying the rewired handler still
    // produces the exact same read-side projections it did with the old
    // CustomFieldScalarExtractor.ExtractScalar switch. Mocking
    // _registry.Get(...).Project(...) would just re-assert "the handler calls what
    // I told it to call" and defeat that purpose.
    private readonly IValueTypeHandlerRegistry _registry;

    private readonly GetBulkEntityCustomFieldValuesQueryHandler _handler;

    public GetBulkEntityCustomFieldValuesQueryHandlerTests()
    {
        _registry = new ValueTypeHandlerRegistry(new IValueTypeHandler[]
        {
            new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
            new NumberValueTypeHandler(_l),
            new BooleanValueTypeHandler(_l),
            new DateValueTypeHandler(_l),
            new SelectValueTypeHandler(_l),
        });
        _featureProvider.GetFeatures().Returns(new List<FeatureDefinition>
        {
            new(CustomFieldsCutoverFlags.FlagNameFor("party.person"), "Cutover", "تحويل",
                ValueType: "Boolean", DefaultValue: "false"),
        });
        _handler = new GetBulkEntityCustomFieldValuesQueryHandler(
            _definitions, _values, _entityFieldValues, _entityTypes, _existence, _currentUser, _idEncryption, _l,
            _featureChecker, Options.Create(_cutoverOptions), new[] { _featureProvider }, _registry);
    }

    private static EntityTypeItem PartyPersonType() =>
        new("party.person", "PartyKernel", "Party Person", "الشخص", "party-people");

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.Get("bogus.type").Returns((EntityTypeItem?)null);

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("bogus.type", ["id1"]), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenCallerLacksOwnerResourcePermission()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(false);

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["id1"]), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenOwnerIdCountExceedsCap()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        var tooMany = Enumerable.Range(0, 101).Select(i => $"id-{i}").ToList();

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", tooMany), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _values.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldReturnColumnsOnly_WhenOwnerIdsIsEmpty()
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
            new GetBulkEntityCustomFieldValuesQuery("party.person", []), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Columns.Should().ContainSingle();
        result.Value.Columns[0].Key.Should().Be("shirt_size");
        result.Value.ValuesByOwnerId.Should().BeEmpty();
        await _existence.DidNotReceiveWithAnyArgs().ExistsBatchAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_ShouldOmitOwner_WhenIdIsMalformed()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = Guid.NewGuid(), EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("not-a-real-id").Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["not-a-real-id"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId.Should().BeEmpty();
        await _existence.DidNotReceiveWithAnyArgs().ExistsBatchAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_ShouldOmitOwner_WhenRecordDoesNotExistInCallerTenant()
    {
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = Guid.NewGuid(), EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(ownerId)),
                tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>());

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["encrypted-owner-id"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId.Should().BeEmpty();
        await _values.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldKeyValuesByTheCallersOwnRequestIdString_AndMergeCorrectly()
    {
        var ownerId1 = Guid.NewGuid();
        var ownerId2 = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { OwnerEntityId = ownerId1, CustomFieldId = fieldId, ValueText = "M" },
                // ownerId2 has no stored value -- must still appear in the response
                // with an empty cell, not be dropped from the dictionary entirely.
            });
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["enc-1", "enc-2"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId.Should().ContainKey("enc-1");
        result.Value.ValuesByOwnerId.Should().ContainKey("enc-2");
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("M");
        result.Value.ValuesByOwnerId["enc-2"]["shirt_size"].Should().BeNull();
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
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { ownerId });
        _values.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { OwnerEntityId = ownerId, CustomFieldId = fieldId, TenantId = null, ValueText = "GLOBAL-DEFAULT" },
                new() { OwnerEntityId = ownerId, CustomFieldId = fieldId, TenantId = tenantId, ValueText = "M" },
            });
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["enc-1"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("M");
    }

    [Fact]
    public async Task Handle_ShouldCallExistenceCheckExactlyOnce_RegardlessOfOwnerCount()
    {
        // Regression guard for the N-concurrent-operations-on-one-DbContext bug:
        // the handler must batch the existence check into a single call, never
        // fan out per owner id (that shape previously threw
        // "A second operation was started on this context instance" on any
        // page with 2+ rows -- see design doc GAP 5 / W0-2).
        var tenantId = Guid.NewGuid();
        var ownerIds = Enumerable.Range(0, 50).Select(_ => Guid.NewGuid()).ToList();
        var encryptedIds = ownerIds.Select((id, i) => $"enc-{i}").ToList();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        // Must be non-empty -- the handler short-circuits before ever reaching the
        // existence check when there are no active definitions for the entity type
        // (see the "no columns to show" branch), which would make this regression
        // test pass for the wrong reason (early return, not a real batched call).
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = Guid.NewGuid(), EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        for (var i = 0; i < ownerIds.Count; i++)
        {
            _idEncryption.TryDecrypt($"enc-{i}").Returns(ownerIds[i]);
        }
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid>(ownerIds));

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", encryptedIds), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _existence.Received(1).ExistsBatchAsync(
            "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>());
        await _existence.DidNotReceiveWithAnyArgs().ExistsAsync(default!, default, default, default);
    }

    // Wave 1 Step 1.4 (D18/D19/D24): read-cutover branch coverage, bulk variant.
    // request.EntityTypeKey is fixed for the whole call, so the flag is checked
    // once per request, not once per owner -- every scenario below seeds 2 owner
    // ids to prove the single check governs both, not a per-owner re-check.

    [Fact]
    public async Task Handle_ShouldReadFromEntityFieldValue_WhenCutoverFlagEnabled()
    {
        _cutoverOptions.Enabled = true;
        var ownerId1 = Guid.NewGuid();
        var ownerId2 = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        // Old-shape values deliberately absent/stale to prove the new-shape path is what's read.
        _values.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());
        _entityFieldValues.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityValueEntity>
            {
                new() { Id = Guid.NewGuid(), OwnerEntityId = ownerId1, FieldDefinitionId = fieldId, TenantId = tenantId, ValueText = "from-new-shape-1" },
                // ownerId2 has no stored value -- must still appear with an empty cell.
            });
        _featureChecker.IsEnabledAsync(tenantId, CustomFieldsCutoverFlags.FlagNameFor("party.person"), Arg.Any<CancellationToken>())
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["enc-1", "enc-2"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("from-new-shape-1");
        result.Value.ValuesByOwnerId["enc-2"]["shirt_size"].Should().BeNull();
        await _featureChecker.Received(1).IsEnabledAsync(
            tenantId, CustomFieldsCutoverFlags.FlagNameFor("party.person"), Arg.Any<CancellationToken>());
        await _values.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldReadFromCustomFieldValue_WhenCutoverFlagDisabled()
    {
        // Kill switch ON, but the per-entity-type feature flag itself is OFF -- proves
        // the feature-checker gating still works correctly underneath the kill switch,
        // not just that the kill switch alone can force old-shape behavior.
        _cutoverOptions.Enabled = true;
        var ownerId1 = Guid.NewGuid();
        var ownerId2 = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { OwnerEntityId = ownerId1, CustomFieldId = fieldId, TenantId = tenantId, ValueText = "from-old-shape-1" },
            });
        _featureChecker.IsEnabledAsync(tenantId, CustomFieldsCutoverFlags.FlagNameFor("party.person"), Arg.Any<CancellationToken>())
            .Returns(false);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["enc-1", "enc-2"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("from-old-shape-1");
        result.Value.ValuesByOwnerId["enc-2"]["shirt_size"].Should().BeNull();
        await _entityFieldValues.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldStayOnOldShape_WhenNoAmbientTenant()
    {
        // Kill switch ON and platform/global context -- TenantId is null, no ambient
        // tenant to check the flag against. Proves the tenant-gate still applies
        // correctly even when the kill switch alone would otherwise allow cutover.
        _cutoverOptions.Enabled = true;
        var ownerId1 = Guid.NewGuid();
        var ownerId2 = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { OwnerEntityId = ownerId1, CustomFieldId = fieldId, ValueText = "from-old-shape-1" },
            });
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["enc-1", "enc-2"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("from-old-shape-1");
        await _featureChecker.DidNotReceiveWithAnyArgs().IsEnabledAsync(default, default!, default);
        await _entityFieldValues.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
        await _values.Received(1).GetByOwnersAsync(
            "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStayOnOldShapeWithoutCallingFeatureChecker_WhenKillSwitchDisabled()
    {
        // The load-bearing proof for Finding 1, bulk variant: kill switch OFF (the
        // default), a real ambient tenant, AND the feature checker stubbed to return
        // true (simulating NoOpFeatureChecker/HttpFeatureChecker's fail-open behavior).
        // Must still read old shape, and the feature checker must never even be called
        // -- a fail-open IFeatureChecker literally cannot matter when the kill switch
        // is off.
        _cutoverOptions.Enabled = false;
        var ownerId1 = Guid.NewGuid();
        var ownerId2 = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { OwnerEntityId = ownerId1, CustomFieldId = fieldId, TenantId = tenantId, ValueText = "from-old-shape-1" },
            });
        _featureChecker.IsEnabledAsync(tenantId, CustomFieldsCutoverFlags.FlagNameFor("party.person"), Arg.Any<CancellationToken>())
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["enc-1", "enc-2"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("from-old-shape-1");
        await _featureChecker.DidNotReceiveWithAnyArgs().IsEnabledAsync(default, default!, default);
        await _entityFieldValues.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldStayOnOldShapeWithoutCallingFeatureChecker_WhenEntityTypeIsNotRegisteredInAnyModuleFeatureProvider()
    {
        // The load-bearing proof for Finding 2 (Step 1.4 final-review), bulk variant:
        // once the environment-wide kill switch is on, the per-entity-type flag check
        // via IFeatureChecker is the ONLY remaining scoping -- and two of this
        // codebase's three IFeatureChecker implementations fail OPEN (return true)
        // when Entitlements is unreachable, simulated here by stubbing it to return
        // true unconditionally. No CustomFields.Cutover.party.person entry is
        // registered by any IModuleFeatureProvider this time -- the guard must catch
        // this BEFORE the async feature-checker call is ever made.
        _cutoverOptions.Enabled = true;
        _featureProvider.GetFeatures().Returns(new List<FeatureDefinition>());
        var ownerId1 = Guid.NewGuid();
        var ownerId2 = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { OwnerEntityId = ownerId1, CustomFieldId = fieldId, TenantId = tenantId, ValueText = "from-old-shape-1" },
            });
        // Simulates a fail-open IFeatureChecker (e.g. an Entitlements outage) -- must
        // never even be reached, let alone matter.
        _featureChecker.IsEnabledAsync(tenantId, CustomFieldsCutoverFlags.FlagNameFor("party.person"), Arg.Any<CancellationToken>())
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["enc-1", "enc-2"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("from-old-shape-1");
        await _featureChecker.DidNotReceiveWithAnyArgs().IsEnabledAsync(default, default!, default);
        await _entityFieldValues.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldReadSelectValueDirectlyFromValueText_NotViaValueOptionIdLabelResolution_WhenCutoverFlagEnabled()
    {
        // Step 1.4 final-review Fix 6, bulk variant: every pre-existing cutover-branch
        // test above uses CustomFieldValueType.Text -- D19's core claim (that Select's
        // scalar is safely read from EntityFieldValue.ValueText directly, WITHOUT
        // resolving through ValueOptionId/FieldOption) has zero cutover-path coverage
        // without this. ValueOptionId here deliberately resolves to a DIFFERENT label
        // ("High") than ValueText ("Medium") -- if the handler ever resolved through
        // ValueOptionId instead of reading ValueText directly, this test would catch
        // it by returning the wrong value.
        _cutoverOptions.Enabled = true;
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Select,
                        Options = "Small\nMedium\nHigh", IsActive = true },
            });
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { ownerId });
        _entityFieldValues.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityValueEntity>
            {
                // ValueOptionId resolves to a label ("High") that DIFFERS from
                // ValueText ("Medium") -- proves the response comes from ValueText
                // directly, never a ValueOptionId -> FieldOption.LabelEn lookup.
                new() { Id = Guid.NewGuid(), OwnerEntityId = ownerId, FieldDefinitionId = fieldId, TenantId = tenantId,
                        ValueText = "Medium", ValueOptionId = optionId },
            });
        _featureChecker.IsEnabledAsync(tenantId, CustomFieldsCutoverFlags.FlagNameFor("party.person"), Arg.Any<CancellationToken>())
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["enc-1"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("Medium");
        // D18: the options LIST still comes from CustomField.Options regardless of
        // which shape the scalar came from -- must hold under cutover too.
        result.Value.Columns.Should().ContainSingle();
        result.Value.Columns[0].Options.Should().BeEquivalentTo(new[] { "Small", "Medium", "High" });
    }

    [Fact]
    public async Task Handle_ShouldReturnNullValue_NotThrow_ForEveryOwnerInTheBatch_WhenFieldsValueTypeHasNoRegisteredHandler()
    {
        // task-8 review Item 1 -- the bulk-specific, worse-blast-radius case: the
        // response dictionary is only returned after the WHOLE nested owner/
        // definition loop completes, and ValueType lives on the shared field
        // definition (fetched once, outside the owner loop). Get() throwing on one
        // corrupt/out-of-range persisted ValueType would discard the ENTIRE batch of
        // up to MaxOwnerIds (100) unrelated owners, not just one field on one owner.
        // TryGet must degrade that one field/owner cell to null instead, for EVERY
        // owner in the batch, matching the deleted CustomFieldScalarExtractor's
        // `_ => null` default arm. Unreachable via any of the 5 real
        // CustomFieldValueType members today, so this test builds a deliberately
        // incomplete registry (Boolean's handler omitted) rather than relying on real
        // corrupt data.
        var gapRegistry = new ValueTypeHandlerRegistry(new IValueTypeHandler[]
        {
            new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
            new NumberValueTypeHandler(_l),
            new DateValueTypeHandler(_l),
            new SelectValueTypeHandler(_l),
        });
        var handler = new GetBulkEntityCustomFieldValuesQueryHandler(
            _definitions, _values, _entityFieldValues, _entityTypes, _existence, _currentUser, _idEncryption, _l,
            _featureChecker, Options.Create(_cutoverOptions), new[] { _featureProvider }, gapRegistry);

        var ownerId1 = Guid.NewGuid();
        var ownerId2 = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "is_active",
                        LabelEn = "Is Active", ValueType = CustomFieldValueType.Boolean, IsActive = true },
            });
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence.ExistsBatchAsync(
                "party.person", Arg.Any<IReadOnlyCollection<Guid>>(), tenantId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values.GetByOwnersAsync("party.person", Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { OwnerEntityId = ownerId1, CustomFieldId = fieldId, ValueBoolean = true },
                new() { OwnerEntityId = ownerId2, CustomFieldId = fieldId, ValueBoolean = false },
            });
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("party.person", ["enc-1", "enc-2"]), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["is_active"].Should().BeNull();
        result.Value.ValuesByOwnerId["enc-2"]["is_active"].Should().BeNull();
    }
}
