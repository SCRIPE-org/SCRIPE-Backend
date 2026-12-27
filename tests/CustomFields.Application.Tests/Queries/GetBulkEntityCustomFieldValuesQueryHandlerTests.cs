using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Queries;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CustomFields.Application.Tests.Queries;

using Entity = CustomFields.Domain.Entities.CustomField;
using EntityValueEntity = CustomFields.Domain.Entities.EntityFieldValue;
using ValueEntity = CustomFields.Domain.Entities.CustomFieldValue;

public sealed class GetBulkEntityCustomFieldValuesQueryHandlerTests
{
    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();

    // Defaults to no rules (NSubstitute returns an empty list), so every pre-existing test
    // in this file runs in the same no-visibility-rules state it always did.
    private readonly IFieldVisibilityRuleLoader _visibilityRules =
        Substitute.For<IFieldVisibilityRuleLoader>();
    private readonly ICustomFieldValueRepository _values =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues =
        Substitute.For<IEntityFieldValueRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _existence =
        Substitute.For<IEntityExistenceRegistry>();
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
    // registering "contacts.person"'s cutover flag so every pre-existing cutover-branch
    // test below (all of which use "contacts.person") keeps passing unmodified; the one
    // test that needs the OPPOSITE (an unregistered entity type) overrides this.
    // Mirrors GetEntityCustomFieldValuesQueryHandlerTests's fixture exactly.
    private readonly IModuleFeatureProvider _featureProvider =
        Substitute.For<IModuleFeatureProvider>();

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
        _registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
                new NumberValueTypeHandler(_l),
                new BooleanValueTypeHandler(_l),
                new DateValueTypeHandler(_l),
                new SelectValueTypeHandler(_l),
            }
        );
        _featureProvider
            .GetFeatures()
            .Returns(
                new List<FeatureDefinition>
                {
                    new(
                        CustomFieldsCutoverFlags.FlagNameFor("contacts.person"),
                        "Cutover",
                        "تحويل",
                        ValueType: "Boolean",
                        DefaultValue: "false"
                    ),
                }
            );
        _handler = new GetBulkEntityCustomFieldValuesQueryHandler(
            _definitions,
            _values,
            _entityFieldValues,
            _entityTypes,
            _existence,
            _currentUser,
            _idEncryption,
            _l,
            _featureChecker,
            Options.Create(_cutoverOptions),
            new[] { _featureProvider },
            _registry,
            new CustomFieldRestrictionResolver(
                _currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            _visibilityRules,
            // The REAL evaluator: a pure function, so substituting it would make these
            // assertions statements about a mock rather than about behaviour.
            new FieldVisibilityEvaluator()
        );
    }

    private static EntityTypeItem ContactPersonType() =>
        new("contacts.person", "Contacts", "Contact Person", "الشخص", "person-profiles");

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.Get("bogus.type").Returns((EntityTypeItem?)null);

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("bogus.type", ["id1"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenCallerLacksOwnerResourcePermission()
    {
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(false);

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["id1"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenOwnerIdCountExceedsCap()
    {
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        var tooMany = Enumerable.Range(0, 101).Select(i => $"id-{i}").ToList();

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", tooMany),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _values.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldReturnColumnsOnly_WhenOwnerIdsIsEmpty()
    {
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", []),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Columns.Should().ContainSingle();
        result.Value.Columns[0].Key.Should().Be("shirt_size");
        result.Value.ValuesByOwnerId.Should().BeEmpty();
        await _existence
            .DidNotReceiveWithAnyArgs()
            .ExistsBatchAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_ShouldOmitOwner_WhenIdIsMalformed()
    {
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("not-a-real-id").Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["not-a-real-id"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId.Should().BeEmpty();
        await _existence
            .DidNotReceiveWithAnyArgs()
            .ExistsBatchAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_ShouldOmitOwner_WhenRecordDoesNotExistInCallerTenant()
    {
        var ownerId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(ownerId);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(ownerId)),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid>());

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["encrypted-owner-id"]),
            CancellationToken.None
        );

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
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = fieldId,
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        OwnerEntityId = ownerId1,
                        CustomFieldId = fieldId,
                        ValueText = "M",
                    },
                    // ownerId2 has no stored value -- must still appear in the response
                    // with an empty cell, not be dropped from the dictionary entirely.
                }
            );
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["enc-1", "enc-2"]),
            CancellationToken.None
        );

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
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = fieldId,
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerId });
        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        OwnerEntityId = ownerId,
                        CustomFieldId = fieldId,
                        TenantId = null,
                        ValueText = "GLOBAL-DEFAULT",
                    },
                    new()
                    {
                        OwnerEntityId = ownerId,
                        CustomFieldId = fieldId,
                        TenantId = tenantId,
                        ValueText = "M",
                    },
                }
            );
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["enc-1"]),
            CancellationToken.None
        );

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
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        // Must be non-empty -- the handler short-circuits before ever reaching the
        // existence check when there are no active definitions for the entity type
        // (see the "no columns to show" branch), which would make this regression
        // test pass for the wrong reason (early return, not a real batched call).
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        for (var i = 0; i < ownerIds.Count; i++)
        {
            _idEncryption.TryDecrypt($"enc-{i}").Returns(ownerIds[i]);
        }
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid>(ownerIds));

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", encryptedIds),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _existence
            .Received(1)
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            );
        await _existence
            .DidNotReceiveWithAnyArgs()
            .ExistsAsync(default!, default, default, default);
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
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = fieldId,
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        // Old-shape values deliberately absent/stale to prove the new-shape path is what's read.
        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<ValueEntity>());
        _entityFieldValues
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<EntityValueEntity>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        OwnerEntityId = ownerId1,
                        FieldDefinitionId = fieldId,
                        TenantId = tenantId,
                        ValueText = "from-new-shape-1",
                    },
                    // ownerId2 has no stored value -- must still appear with an empty cell.
                }
            );
        _featureChecker
            .IsEnabledAsync(
                tenantId,
                CustomFieldsCutoverFlags.FlagNameFor("contacts.person"),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["enc-1", "enc-2"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("from-new-shape-1");
        result.Value.ValuesByOwnerId["enc-2"]["shirt_size"].Should().BeNull();
        await _featureChecker
            .Received(1)
            .IsEnabledAsync(
                tenantId,
                CustomFieldsCutoverFlags.FlagNameFor("contacts.person"),
                Arg.Any<CancellationToken>()
            );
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
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = fieldId,
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        OwnerEntityId = ownerId1,
                        CustomFieldId = fieldId,
                        TenantId = tenantId,
                        ValueText = "from-old-shape-1",
                    },
                }
            );
        _featureChecker
            .IsEnabledAsync(
                tenantId,
                CustomFieldsCutoverFlags.FlagNameFor("contacts.person"),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["enc-1", "enc-2"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("from-old-shape-1");
        result.Value.ValuesByOwnerId["enc-2"]["shirt_size"].Should().BeNull();
        await _entityFieldValues
            .DidNotReceiveWithAnyArgs()
            .GetByOwnersAsync(default!, default!, default);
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
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = fieldId,
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        OwnerEntityId = ownerId1,
                        CustomFieldId = fieldId,
                        ValueText = "from-old-shape-1",
                    },
                }
            );
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["enc-1", "enc-2"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("from-old-shape-1");
        await _featureChecker.DidNotReceiveWithAnyArgs().IsEnabledAsync(default, default!, default);
        await _entityFieldValues
            .DidNotReceiveWithAnyArgs()
            .GetByOwnersAsync(default!, default!, default);
        await _values
            .Received(1)
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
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
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = fieldId,
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        OwnerEntityId = ownerId1,
                        CustomFieldId = fieldId,
                        TenantId = tenantId,
                        ValueText = "from-old-shape-1",
                    },
                }
            );
        _featureChecker
            .IsEnabledAsync(
                tenantId,
                CustomFieldsCutoverFlags.FlagNameFor("contacts.person"),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["enc-1", "enc-2"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("from-old-shape-1");
        await _featureChecker.DidNotReceiveWithAnyArgs().IsEnabledAsync(default, default!, default);
        await _entityFieldValues
            .DidNotReceiveWithAnyArgs()
            .GetByOwnersAsync(default!, default!, default);
    }

    [Fact]
    public async Task Handle_ShouldStayOnOldShapeWithoutCallingFeatureChecker_WhenEntityTypeIsNotRegisteredInAnyModuleFeatureProvider()
    {
        // The load-bearing proof for Finding 2 (Step 1.4 final-review), bulk variant:
        // once the environment-wide kill switch is on, the per-entity-type flag check
        // via IFeatureChecker is the ONLY remaining scoping -- and two of this
        // codebase's three IFeatureChecker implementations fail OPEN (return true)
        // when Entitlements is unreachable, simulated here by stubbing it to return
        // true unconditionally. No CustomFields.Cutover.contact.person entry is
        // registered by any IModuleFeatureProvider this time -- the guard must catch
        // this BEFORE the async feature-checker call is ever made.
        _cutoverOptions.Enabled = true;
        _featureProvider.GetFeatures().Returns(new List<FeatureDefinition>());
        var ownerId1 = Guid.NewGuid();
        var ownerId2 = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = fieldId,
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        OwnerEntityId = ownerId1,
                        CustomFieldId = fieldId,
                        TenantId = tenantId,
                        ValueText = "from-old-shape-1",
                    },
                }
            );
        // Simulates a fail-open IFeatureChecker (e.g. an Entitlements outage) -- must
        // never even be reached, let alone matter.
        _featureChecker
            .IsEnabledAsync(
                tenantId,
                CustomFieldsCutoverFlags.FlagNameFor("contacts.person"),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["enc-1", "enc-2"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("from-old-shape-1");
        await _featureChecker.DidNotReceiveWithAnyArgs().IsEnabledAsync(default, default!, default);
        await _entityFieldValues
            .DidNotReceiveWithAnyArgs()
            .GetByOwnersAsync(default!, default!, default);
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
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = fieldId,
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Select,
                        Options = "Small\nMedium\nHigh",
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerId });
        _entityFieldValues
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<EntityValueEntity>
                {
                    // ValueOptionId resolves to a label ("High") that DIFFERS from
                    // ValueText ("Medium") -- proves the response comes from ValueText
                    // directly, never a ValueOptionId -> FieldOption.LabelEn lookup.
                    new()
                    {
                        Id = Guid.NewGuid(),
                        OwnerEntityId = ownerId,
                        FieldDefinitionId = fieldId,
                        TenantId = tenantId,
                        ValueText = "Medium",
                        ValueOptionId = optionId,
                    },
                }
            );
        _featureChecker
            .IsEnabledAsync(
                tenantId,
                CustomFieldsCutoverFlags.FlagNameFor("contacts.person"),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["enc-1"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["shirt_size"].Should().Be("Medium");
        // D18: the options LIST still comes from CustomField.Options regardless of
        // which shape the scalar came from -- must hold under cutover too.
        result.Value.Columns.Should().ContainSingle();
        result
            .Value.Columns[0]
            .Options.Should()
            .BeEquivalentTo(new[] { "Small", "Medium", "High" });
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
        var gapRegistry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
                new NumberValueTypeHandler(_l),
                new DateValueTypeHandler(_l),
                new SelectValueTypeHandler(_l),
            }
        );
        var handler = new GetBulkEntityCustomFieldValuesQueryHandler(
            _definitions,
            _values,
            _entityFieldValues,
            _entityTypes,
            _existence,
            _currentUser,
            _idEncryption,
            _l,
            _featureChecker,
            Options.Create(_cutoverOptions),
            new[] { _featureProvider },
            gapRegistry,
            new CustomFieldRestrictionResolver(
                _currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            _visibilityRules,
            // The REAL evaluator: a pure function, so substituting it would make these
            // assertions statements about a mock rather than about behaviour.
            new FieldVisibilityEvaluator()
        );

        var ownerId1 = Guid.NewGuid();
        var ownerId2 = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = fieldId,
                        EntityTypeKey = "contacts.person",
                        Key = "is_active",
                        LabelEn = "Is Active",
                        ValueType = CustomFieldValueType.Boolean,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("enc-1").Returns(ownerId1);
        _idEncryption.TryDecrypt("enc-2").Returns(ownerId2);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerId1, ownerId2 });
        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        OwnerEntityId = ownerId1,
                        CustomFieldId = fieldId,
                        ValueBoolean = true,
                    },
                    new()
                    {
                        OwnerEntityId = ownerId2,
                        CustomFieldId = fieldId,
                        ValueBoolean = false,
                    },
                }
            );
        _idEncryption.Encrypt(fieldId).Returns("encrypted-field-id");

        var result = await handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["enc-1", "enc-2"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ValuesByOwnerId["enc-1"]["is_active"].Should().BeNull();
        result.Value.ValuesByOwnerId["enc-2"]["is_active"].Should().BeNull();
    }

    // -- Tier 1 field-level security, read side (pre-plan rulings R1, R2, R3) ----
    //
    // The table shape has TWO places a restricted field could leak from -- the Columns
    // header list and each owner's value map -- and they are filtered from one source, so
    // the pair can never disagree. Both are asserted separately below, because a column
    // whose key is missing from the values (or the reverse) is exactly the drift that
    // produces a blank column nobody can explain.

    /// <summary>Configures the caller's restricted-field set for the host resource.</summary>
    private void RestrictFields(params string[] keys) =>
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>> { ["person-profiles"] = keys.ToList() }
        );

    [Fact]
    public async Task Handle_ShouldOmitARestrictedFieldFromBothColumnsAndValues()
    {
        var ownerGuid = Guid.NewGuid();
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        var salaryId = Guid.NewGuid();
        var nicknameId = Guid.NewGuid();
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = salaryId,
                        EntityTypeKey = "contacts.person",
                        Key = "salary",
                        LabelEn = "Salary",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                    new()
                    {
                        Id = nicknameId,
                        EntityTypeKey = "contacts.person",
                        Key = "nickname",
                        LabelEn = "Nickname",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("owner-1").Returns(ownerGuid);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-field-id");
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerGuid });
        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        CustomFieldId = salaryId,
                        OwnerEntityId = ownerGuid,
                        ValueText = "99000",
                    },
                    new()
                    {
                        Id = Guid.NewGuid(),
                        CustomFieldId = nicknameId,
                        OwnerEntityId = ownerGuid,
                        ValueText = "Sef",
                    },
                }
            );
        RestrictFields("salary");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["owner-1"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Columns.Select(c => c.Key)
            .Should()
            .BeEquivalentTo(["nickname"], options => options.IgnoringCollectionOrder());
        var row = result.Value.ValuesByOwnerId["owner-1"];
        // The value map must not carry the key at all -- not the key with a null value.
        row.Should().NotContainKey("salary");
        row["nickname"].Should().Be("Sef");
    }

    [Fact]
    public async Task Handle_ShouldReturnNoColumnsAtAll_WhenEveryFieldIsRestricted()
    {
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        EntityTypeKey = "contacts.person",
                        Key = "salary",
                        LabelEn = "Salary",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        RestrictFields("salary");

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", ["owner-1"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Columns.Should().BeEmpty();
        result.Value.ValuesByOwnerId.Should().BeEmpty();
        // Filtering before the short-circuit means the decrypt/existence/value round trip
        // is skipped entirely when there is nothing the caller may see.
        await _values.DidNotReceiveWithAnyArgs().GetByOwnersAsync(default!, default!, default);
    }

    // ── Wave 5 row 5.3: visibility rules, read side, PER RECORD ─────────────────────────────────

    private static readonly Guid BulkStatusId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
    private static readonly Guid BulkReasonId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");
    private static readonly Guid OwnerA = Guid.Parse("bbbbbbbb-0000-0000-0000-00000000000a");
    private static readonly Guid OwnerB = Guid.Parse("bbbbbbbb-0000-0000-0000-00000000000b");

    /// <summary>
    /// Two owners of the same entity type with DIFFERENT status values, so one record's "reason" is
    /// hidden and the other's is not. That difference is the whole point: visibility varies per row
    /// while a column exists once per result set.
    /// </summary>
    private void TwoOwnersDifferingByStatus()
    {
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = BulkStatusId,
                        EntityTypeKey = "contacts.person",
                        Key = "status",
                        LabelEn = "Status",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                    new()
                    {
                        Id = BulkReasonId,
                        EntityTypeKey = "contacts.person",
                        Key = "reason",
                        LabelEn = "Termination Reason",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _idEncryption.TryDecrypt("owner-a").Returns(OwnerA);
        _idEncryption.TryDecrypt("owner-b").Returns(OwnerB);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-field-id");
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { OwnerA, OwnerB });
        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    // A is terminated -> reason visible.
                    new()
                    {
                        Id = Guid.NewGuid(),
                        CustomFieldId = BulkStatusId,
                        OwnerEntityId = OwnerA,
                        ValueText = "terminated",
                    },
                    new()
                    {
                        Id = Guid.NewGuid(),
                        CustomFieldId = BulkReasonId,
                        OwnerEntityId = OwnerA,
                        ValueText = "redundancy",
                    },
                    // B is active -> reason hidden, even though a value is stored.
                    new()
                    {
                        Id = Guid.NewGuid(),
                        CustomFieldId = BulkStatusId,
                        OwnerEntityId = OwnerB,
                        ValueText = "active",
                    },
                    new()
                    {
                        Id = Guid.NewGuid(),
                        CustomFieldId = BulkReasonId,
                        OwnerEntityId = OwnerB,
                        ValueText = "resigned",
                    },
                }
            );
    }

    private void BulkReasonVisibleWhenStatusEquals(string comparand) =>
        _visibilityRules
            .LoadAsync(
                Arg.Any<IReadOnlyList<Entity>>(),
                Arg.Any<IReadOnlyDictionary<Guid, CustomFields.Domain.Entities.FieldVersion>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVisibilityRuleInput>
                {
                    new(
                        "reason",
                        "{\"version\":1,\"visibleWhen\":{\"fieldKey\":\"status\",\"operator\":\"equals\","
                            + "\"value\":\""
                            + comparand
                            + "\"}}",
                        0,
                        Guid.NewGuid()
                    ),
                }
            );

    private static GetBulkEntityCustomFieldValuesQuery TwoOwnerQuery() =>
        new("contacts.person", new List<string> { "owner-a", "owner-b" });

    [Fact]
    public async Task Handle_ShouldHidePerRecord_NotPerResultSet()
    {
        TwoOwnersDifferingByStatus();
        BulkReasonVisibleWhenStatusEquals("terminated");

        var result = await _handler.Handle(TwoOwnerQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        // Same field, same request, opposite outcomes -- which is exactly why this cannot be expressed
        // by dropping a column.
        result.Value.ValuesByOwnerId["owner-a"]["reason"].Should().Be("redundancy");
        result.Value.ValuesByOwnerId["owner-b"]["reason"].Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldKeepTheColumn_EvenWhenHiddenForEveryRow()
    {
        TwoOwnersDifferingByStatus();
        // Nobody satisfies this, so "reason" is hidden for every row.
        BulkReasonVisibleWhenStatusEquals("no-such-status");

        var result = await _handler.Handle(TwoOwnerQuery(), CancellationToken.None);

        // The column survives. Dropping it would hide the field for every record because it happened
        // to be hidden for all of them in THIS page -- a different statement entirely, and one that
        // would flicker as the page changes.
        result.Value.Columns.Select(c => c.Key).Should().Contain("reason");
        // And the invariant every-definition-has-an-entry-per-owner is preserved.
        result.Value.ValuesByOwnerId["owner-a"].Should().ContainKey("reason");
        result.Value.ValuesByOwnerId["owner-b"].Should().ContainKey("reason");
    }

    [Fact]
    public async Task Handle_ShouldReportHiddenKeysPerOwner()
    {
        TwoOwnersDifferingByStatus();
        BulkReasonVisibleWhenStatusEquals("terminated");

        var result = await _handler.Handle(TwoOwnerQuery(), CancellationToken.None);

        (result.Value.HiddenKeysByOwnerId is not null).Should().BeTrue();
        result.Value.HiddenKeysByOwnerId!.Should().NotContainKey("owner-a");
        result.Value.HiddenKeysByOwnerId["owner-b"].Should().BeEquivalentTo(new[] { "reason" });
    }

    [Fact]
    public async Task Handle_ShouldReportNoHiddenChannel_WhenNoRulesExist()
    {
        // Inert when the feature is unused -- the state every pre-existing test in this file runs in.
        TwoOwnersDifferingByStatus();

        var result = await _handler.Handle(TwoOwnerQuery(), CancellationToken.None);

        (result.Value.HiddenKeysByOwnerId is null).Should().BeTrue();
        result.Value.ValuesByOwnerId["owner-b"]["reason"].Should().Be("resigned");
    }

    [Fact]
    public async Task Handle_ShouldLoadRulesOnce_NotOncePerOwner()
    {
        // Rules are configuration and do not vary per record; only the outcome does. Loading per owner
        // would multiply a database round trip by the page size (up to 100).
        TwoOwnersDifferingByStatus();
        BulkReasonVisibleWhenStatusEquals("terminated");

        await _handler.Handle(TwoOwnerQuery(), CancellationToken.None);

        await _visibilityRules
            .Received(1)
            .LoadAsync(
                Arg.Any<IReadOnlyList<Entity>>(),
                Arg.Any<IReadOnlyDictionary<Guid, CustomFields.Domain.Entities.FieldVersion>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldOmitSensitiveColumns_WhenCallerLacksViewSensitivePermission()
    {
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.HasPermission("custom-fields.view-sensitive").Returns(false);
        _currentUser.IsSystemProtectedUser.Returns(false);

        var normalDef = new Entity
        {
            Id = Guid.NewGuid(),
            Key = "normal_field",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.None,
        };
        var sensitiveDef = new Entity
        {
            Id = Guid.NewGuid(),
            Key = "ssn_field",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.Confidential,
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { normalDef, sensitiveDef });

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", new List<string>()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Columns.Select(c => c.Key).Should().Contain("normal_field");
        result.Value.Columns.Select(c => c.Key).Should().NotContain("ssn_field");
    }

    [Fact]
    public async Task Handle_ShouldIncludeSensitiveColumnsWithMaskedValues_WhenCallerHasViewSensitivePermission()
    {
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.HasPermission("custom-fields.view-sensitive").Returns(true);
        _currentUser.IsSystemProtectedUser.Returns(false);

        var ownerId = Guid.NewGuid();
        _idEncryption.TryDecrypt("owner-1").Returns(ownerId);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<List<Guid>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerId });

        var sensitiveDef = new Entity
        {
            Id = Guid.NewGuid(),
            Key = "ssn_field",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.Confidential,
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { sensitiveDef });

        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        CustomFieldId = sensitiveDef.Id,
                        OwnerEntityId = ownerId,
                        ValueText = "123-45-6789",
                    },
                }
            );

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", new List<string> { "owner-1" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Columns.Select(c => c.Key).Should().Contain("ssn_field");
        result.Value.ValuesByOwnerId["owner-1"]["ssn_field"].Should().Be("••••••••");
    }

    [Fact]
    public async Task Handle_ShouldIncludeSensitiveColumnsWithMaskedValues_WhenCallerIsSystemProtectedUser()
    {
        _entityTypes.Get("contacts.person").Returns(ContactPersonType());
        _currentUser.HasPermission("person-profiles.view").Returns(true);
        _currentUser.HasPermission("custom-fields.view-sensitive").Returns(false);
        _currentUser.IsSystemProtectedUser.Returns(true);

        var ownerId = Guid.NewGuid();
        _idEncryption.TryDecrypt("owner-1").Returns(ownerId);
        _existence
            .ExistsBatchAsync(
                "contacts.person",
                Arg.Any<List<Guid>>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<Guid> { ownerId });

        var sensitiveDef = new Entity
        {
            Id = Guid.NewGuid(),
            Key = "secret_field",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.Restricted,
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { sensitiveDef });

        _values
            .GetByOwnersAsync(
                "contacts.person",
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        CustomFieldId = sensitiveDef.Id,
                        OwnerEntityId = ownerId,
                        ValueText = "super-secret",
                    },
                }
            );

        var result = await _handler.Handle(
            new GetBulkEntityCustomFieldValuesQuery("contacts.person", new List<string> { "owner-1" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Columns.Select(c => c.Key).Should().Contain("secret_field");
        result.Value.ValuesByOwnerId["owner-1"]["secret_field"].Should().Be("••••••••");
    }
}
