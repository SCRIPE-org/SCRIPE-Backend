using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Queries;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.Services;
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

    // Step 1.4 final-review Fix 2: the code-level entity-type allow-list guard, backed
    // by IEnumerable<IModuleFeatureProvider> (the same source of truth
    // CustomFieldsFeatureProvider itself registers flags through). Defaults to
    // registering "party.person"'s cutover flag so every pre-existing cutover-branch
    // test below (all of which use "party.person") keeps passing unmodified; the one
    // test that needs the OPPOSITE (an unregistered entity type) overrides this.
    private readonly IModuleFeatureProvider _featureProvider = Substitute.For<IModuleFeatureProvider>();

    // Real registry + real handlers (not mocked): mirrors
    // SaveEntityCustomFieldValuesCommandHandlerTests's own fixture -- this file's
    // whole point (Task 8, Wave 2 Step 2.1) is verifying the rewired handler still
    // produces the exact same read-side projections it did with the old
    // CustomFieldScalarExtractor.ExtractScalar switch. Mocking
    // _registry.Get(...).Project(...) would just re-assert "the handler calls what
    // I told it to call" and defeat that purpose.
    private readonly IValueTypeHandlerRegistry _registry;

    private readonly GetEntityCustomFieldValuesQueryHandler _handler;

    public GetEntityCustomFieldValuesQueryHandlerTests()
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
        _handler = new GetEntityCustomFieldValuesQueryHandler(
            _definitions, _values, _entityFieldValues, _entityTypes, _existence, _currentUser, _idEncryption, _l,
            _featureChecker, Options.Create(_cutoverOptions), new[] { _featureProvider }, _registry,
            new CustomFieldRestrictionResolver(
                _currentUser, NullLogger<CustomFieldRestrictionResolver>.Instance));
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

    [Fact]
    public async Task Handle_ShouldStayOnOldShapeWithoutCallingFeatureChecker_WhenEntityTypeIsNotRegisteredInAnyModuleFeatureProvider()
    {
        // The load-bearing proof for Finding 2 (Step 1.4 final-review): once the
        // environment-wide kill switch is on, the per-entity-type flag check via
        // IFeatureChecker is the ONLY remaining scoping -- and two of this codebase's
        // three IFeatureChecker implementations fail OPEN (return true) when
        // Entitlements is unreachable, simulated here by stubbing it to return true
        // unconditionally. Without a code-level allow-list independent of
        // IFeatureChecker, that would cut over every entity type, not just the ones
        // actually registered in code. No CustomFields.Cutover.party.person entry is
        // registered by any IModuleFeatureProvider this time -- the guard must catch
        // this BEFORE the async feature-checker call is ever made.
        _cutoverOptions.Enabled = true;
        _featureProvider.GetFeatures().Returns(new List<FeatureDefinition>());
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
        // Simulates a fail-open IFeatureChecker (e.g. an Entitlements outage) -- must
        // never even be reached, let alone matter.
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

    [Fact]
    public async Task Handle_ShouldReadSelectValueDirectlyFromValueText_NotViaValueOptionIdLabelResolution_WhenCutoverFlagEnabled()
    {
        // Step 1.4 final-review Fix 6: every pre-existing cutover-branch test above
        // uses CustomFieldValueType.Text -- D19's core claim (that Select's scalar is
        // safely read from EntityFieldValue.ValueText directly, WITHOUT resolving
        // through ValueOptionId/FieldOption) has zero cutover-path coverage without
        // this. ValueOptionId here deliberately resolves to a DIFFERENT label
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
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence.ExistsAsync("party.person", ownerId, tenantId, Arg.Any<CancellationToken>())
            .Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "shirt_size",
                        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Select,
                        Options = "Small\nMedium\nHigh", IsActive = true },
            });
        _entityFieldValues.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<EntityValueEntity>
            {
                // ValueOptionId resolves to a label ("High") that DIFFERS from
                // ValueText ("Medium") -- proves the response comes from ValueText
                // directly, never a ValueOptionId -> FieldOption.LabelEn lookup.
                new() { Id = Guid.NewGuid(), FieldDefinitionId = fieldId, TenantId = tenantId,
                        ValueText = "Medium", ValueOptionId = optionId },
            });
        _featureChecker.IsEnabledAsync(tenantId, CustomFieldsCutoverFlags.FlagNameFor("party.person"), Arg.Any<CancellationToken>())
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Value.Should().Be("Medium");
        // D18: the options LIST still comes from CustomField.Options regardless of
        // which shape the scalar came from -- must hold under cutover too.
        result.Value[0].Options.Should().BeEquivalentTo(new[] { "Small", "Medium", "High" });
    }

    [Fact]
    public async Task Handle_ShouldReturnNullValue_NotThrow_WhenFieldsValueTypeHasNoRegisteredHandler()
    {
        // task-8 review Item 1: the handler must use _registry.TryGet (not Get) when
        // projecting a stored value -- an unmapped ValueType has to degrade that one
        // field to null, matching the deleted CustomFieldScalarExtractor's `_ => null`
        // default arm exactly, not throw InvalidOperationException and 500 the whole
        // request. Unreachable via any of the 5 real CustomFieldValueType members
        // today, so this test builds a deliberately incomplete registry (Boolean's
        // handler omitted) rather than relying on real corrupt data, mirroring
        // ValueTypeHandlerRegistryTests.TryGet_ShouldReturnFalse_WhenNoHandlerRegisteredForType's
        // own approach to proving the non-throwing path.
        var gapRegistry = new ValueTypeHandlerRegistry(new IValueTypeHandler[]
        {
            new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
            new NumberValueTypeHandler(_l),
            new DateValueTypeHandler(_l),
            new SelectValueTypeHandler(_l),
        });
        var handler = new GetEntityCustomFieldValuesQueryHandler(
            _definitions, _values, _entityFieldValues, _entityTypes, _existence, _currentUser, _idEncryption, _l,
            _featureChecker, Options.Create(_cutoverOptions), new[] { _featureProvider }, gapRegistry,
            new CustomFieldRestrictionResolver(
                _currentUser, NullLogger<CustomFieldRestrictionResolver>.Instance));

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
                new() { Id = fieldId, EntityTypeKey = "party.person", Key = "is_active",
                        LabelEn = "Is Active", ValueType = CustomFieldValueType.Boolean, IsActive = true },
            });
        _values.GetByOwnerAsync("party.person", ownerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>
            {
                new() { CustomFieldId = fieldId, ValueBoolean = true },
            });
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", "encrypted-owner-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].Value.Should().BeNull();
    }

    // -- Tier 1 field-level security, read side (pre-plan rulings R1, R2, R3) ----
    //
    // This is the shape the response middleware structurally cannot filter: the query
    // returns a LIST where the field's key is a property VALUE (Key) and the datum sits
    // under Value, so no JSON property is named after the field. Enforcement is in the
    // handler, and these cases are what prove it.

    /// <summary>Configures the caller's restricted-field set for the host resource.</summary>
    private void RestrictFields(params string[] keys) =>
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>> { ["party-people"] = keys.ToList() });

    private void TwoDefinitions()
    {
        _entityTypes.Get("party.person").Returns(PartyPersonType());
        _currentUser.HasPermission("party-people.view").Returns(true);
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity>
            {
                new() { Id = Guid.NewGuid(), EntityTypeKey = "party.person", Key = "salary",
                        LabelEn = "Salary", ValueType = CustomFieldValueType.Text, IsActive = true },
                new() { Id = Guid.NewGuid(), EntityTypeKey = "party.person", Key = "nickname",
                        LabelEn = "Nickname", ValueType = CustomFieldValueType.Text, IsActive = true },
            });
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-field-id");
    }

    [Fact]
    public async Task Handle_ShouldOmitARestrictedDefinitionEntirely()
    {
        TwoDefinitions();
        RestrictFields("salary");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        // Omitted, not value-nulled: a labelled entry with a null Value would announce
        // the field's existence, render a control on the form for a field the caller may
        // not see, and be indistinguishable from "no value set".
        result.Value.Select(v => v.Key).Should().BeEquivalentTo("nickname");
        result.Value.Should().NotContain(v => v.Key == "salary");
    }

    [Fact]
    public async Task Handle_ShouldReturnEverything_WhenNothingIsRestricted()
    {
        TwoDefinitions();

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(v => v.Key).Should().BeEquivalentTo("salary", "nickname");
    }

    [Fact]
    public async Task Handle_ShouldIgnoreARestrictionBelongingToAnotherResource()
    {
        TwoDefinitions();
        // Restrictions are keyed by resource. A restriction recorded against `admins`
        // must not reach party.person -- the read-around this whole slice closes ran the
        // other way, and over-applying would be just as wrong.
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>> { ["admins"] = new() { "salary" } });

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Select(v => v.Key).Should().BeEquivalentTo("salary", "nickname");
    }

    [Fact]
    public async Task Handle_ShouldReturnEmpty_WhenEveryDefinitionIsRestricted()
    {
        TwoDefinitions();
        RestrictFields("salary", "nickname");

        var result = await _handler.Handle(
            new GetEntityCustomFieldValuesQuery("party.person", null), CancellationToken.None);

        // An empty list, not an error: "you may see none of this entity type's custom
        // fields" is a valid configuration, and the form simply renders no custom section.
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }
}
