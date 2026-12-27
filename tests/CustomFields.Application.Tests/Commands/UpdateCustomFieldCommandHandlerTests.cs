using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Policies;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

public sealed class UpdateCustomFieldCommandHandlerTests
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
    private readonly IFieldVersionRepository _fieldVersions =
        Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions =
        Substitute.For<IFieldOptionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly Guid _tenantId = Guid.NewGuid();

    // Wave 2 Step 2.1 Task 9: real registry + real handlers (not mocked) -- same
    // "construct directly" convention CreateCustomFieldCommandHandlerTests/
    // GetEntityCustomFieldValuesQueryHandlerTests already use for this handler's
    // own registry-driven Options-ownership check.
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly IFieldGroupRepository _fieldGroups = Substitute.For<IFieldGroupRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IFieldRestrictionQuery _fieldRestrictions =
        Substitute.For<IFieldRestrictionQuery>();

    // Defaults to no rules (NSubstitute yields an empty list), so every pre-existing test in this
    // file runs in the same no-visibility-rules state it always did.
    private readonly IFieldVisibilityRuleLoader _visibilityRules =
        Substitute.For<IFieldVisibilityRuleLoader>();

    private readonly UpdateCustomFieldCommandHandler _handler;

    public UpdateCustomFieldCommandHandlerTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.IsOperationalUser.Returns(true);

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

        _handler = new UpdateCustomFieldCommandHandler(
            _repository,
            _fieldDefinitions,
            _fieldVersions,
            _fieldOptions,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _l,
            _registry,
            _fieldGroups,
            _entityTypes,
            _fieldRestrictions,
            _visibilityRules,
            new CustomFieldScopePolicy(_currentUser, _l)
        );
    }

    private static UpdateCustomFieldCommand Command(string? options = null) =>
        new("encrypted-id", "Updated Label", "تسمية محدثة", null, null, true, options, 5, true);

    [Fact]
    public async Task Handle_ShouldUpdateMetadata_WhenSuccessful()
    {
        var tenantId = Guid.NewGuid();
        var command = Command();
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
            ValueType = CustomFieldValueType.Text,
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _currentUser.TenantId.Returns(tenantId);
        GrantDefinitionPermissions();

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.LabelEn.Should().Be("Updated Label");
        existingEntity.LabelAr.Should().Be("تسمية محدثة");
        existingEntity.IsRequired.Should().BeTrue();
        existingEntity.SortOrder.Should().Be(5);
        // Key and EntityTypeKey are immutable.
        existingEntity.Key.Should().Be("shirt_size");
        existingEntity.EntityTypeKey.Should().Be("contacts.person");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // The permission guard now runs before the lookup, so this test must hold it to reach the
        // NotFound it is actually asserting.
        GrantDefinitionPermissions();

        var command = Command();
        _idEncryption.TryDecrypt(command.Id).Returns((Guid?)null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // The permission guard now runs before the lookup, so this test must hold it to reach the
        // NotFound it is actually asserting.
        GrantDefinitionPermissions();

        var command = Command();
        var decryptedGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenSelectFieldClearsOptions()
    {
        // This test never sets a tenant, so it did not pick up the grant the other paths get. The
        // permission is orthogonal to what it asserts -- that clearing a Select's options is refused --
        // and without it the handler now refuses earlier, for the wrong reason.
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var command = Command(options: null);
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "position",
            LabelEn = "Position",
            ValueType = CustomFieldValueType.Select,
            Options = "gk\ncb",
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTenantPrincipalTriesToUpdateSystemLevelField()
    {
        // P1 ownership guard: a tenant user must not mutate a TenantId=null system-level
        // field exposed to every tenant by the global query filter.
        var tenantId = Guid.NewGuid();
        var command = Command(options: null);
        var decryptedGuid = Guid.NewGuid();
        var systemField = new Entity
        {
            Id = decryptedGuid,
            TenantId = null,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Global Label",
            ValueType = CustomFieldValueType.Text,
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(systemField);
        _currentUser.TenantId.Returns((Guid?)tenantId); // tenant-scoped principal
        GrantDefinitionPermissions();
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        systemField.LabelEn.Should().Be("Global Label"); // unchanged
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Wave 1 Step 1.5 Part A (D25-D27): UpdateCustomFieldCommandHandler dual-writes
    // every definition edit into the FieldDefinition/FieldVersion/FieldOption twin.
    // NOTE: this file has no MakeCustomField/MakeTwin/MakeVersion fixture helpers
    // (the task-3 brief's illustrative names) -- following this file's own real
    // convention (inline `new Entity { ... }` / `new FieldDefinition { ... }`
    // construction, same as DeleteCustomFieldCommandHandlerTests.cs and
    // CreateCustomFieldCommandHandlerTests.cs) instead of introducing new helpers.

    [Fact]
    public async Task Handle_ShouldMirrorFieldDefinitionEdits_WhenTwinExists()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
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

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(twin.Id)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>()); // no version -- definition-only mirror path
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            null,
            null,
            false,
            null,
            5,
            false
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        twin.LabelEn.Should().Be("New Label");
        twin.SortOrder.Should().Be(5);
        twin.IsActive.Should().BeFalse();
        _fieldDefinitions.Received(1).Update(twin);
    }

    // Task-3 fix round (Finding 1/2/7): the old full-replace ("delete all,
    // add all") approach is unusable against the real schema -- FieldOption
    // is ISoftDeletable, so DeleteRange never physically removes a row, and
    // the unique index on (FieldVersionId, Key) has no HasFilter, so a
    // fresh insert of the same just-soft-deleted Key throws a unique-
    // constraint DbUpdateException. The handler now reconciles positionally
    // by Key: matches update in place (preserving Id), only the count
    // beyond the existing set is added, and only the tail surplus (when the
    // new count is smaller) is deactivated (not soft-deleted -- a fix-round-2
    // correction, see the reactivation test further down).
    [Fact]
    public async Task Handle_ShouldReconcileFieldOptionSet_WhenSelectOptionsEdited()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "position",
            LabelEn = "Position",
            ValueType = CustomFieldValueType.Select,
            Options = "Old1\nOld2",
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
        var version = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldDefinitionId = twin.Id,
            VersionNumber = 1,
            ValueType = CustomFieldValueType.Select,
            Status = FieldVersionStatus.Published,
        };
        var oldOption1Id = Guid.NewGuid();
        var oldOption1 = new FieldOption
        {
            Id = oldOption1Id,
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-1",
            LabelEn = "Old1",
        };
        var oldOption2 = new FieldOption
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-2",
            LabelEn = "Old2",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { version });
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(version.Id)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption> { oldOption1, oldOption2 });
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        // 3 desired options -- opt-1 and opt-2 exist (matched by Key and
        // updated in place), opt-3 is new (added). Nothing is surplus.
        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "Label",
            null,
            null,
            null,
            true,
            "New1\nNew2\nNew3",
            0,
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        oldOption1.LabelEn.Should().Be("New1");
        oldOption1.Id.Should().Be(oldOption1Id); // Finding 7: Id preserved on a matched update, not re-minted
        oldOption2.LabelEn.Should().Be("New2");
        _fieldOptions.Received(1).Update(oldOption1);
        _fieldOptions.Received(1).Update(oldOption2);
        _fieldOptions.DidNotReceiveWithAnyArgs().DeleteRange(default!);
        await _fieldOptions
            .Received(1)
            .AddRangeAsync(
                Arg.Is<IEnumerable<FieldOption>>(opts =>
                    opts.Count() == 1
                    && opts.Single().LabelEn == "New3"
                    && opts.Single().Key == "opt-3"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    // Final review (finding I1): pins the CURRENT, INTENDED behavior of the
    // positional-Key reconcile above -- it is not a bug, but nothing in the
    // suite proved it explicitly before this test. FieldOption.Key is minted
    // POSITIONALLY ("opt-{i+1}", from string position in Options via
    // BuildOptions), not derived from the label. So a pure reorder of the
    // same labels -- no growth, no shrink -- matches every desired option to
    // an existing row by its Key/position and relabels that row IN PLACE.
    // "Blue" does not move to a new row; the row that WAS "opt-1"/"Red"
    // becomes "opt-1"/"Blue", same Id throughout. This matters because
    // FieldOption.Id is a real FK target (EntityFieldValue.ValueOptionId) --
    // a reorder silently repoints what every existing stored value's Id
    // means, rather than moving the value forward with its label.
    [Fact]
    public async Task Handle_ShouldRelabelInPlaceByPositionalKey_NotByLabel_WhenOptionsAreReordered()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "color",
            LabelEn = "Color",
            ValueType = CustomFieldValueType.Select,
            Options = "Red\nGreen\nBlue",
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
        var version = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldDefinitionId = twin.Id,
            VersionNumber = 1,
            ValueType = CustomFieldValueType.Select,
            Status = FieldVersionStatus.Published,
        };
        var option1Id = Guid.NewGuid();
        var option2Id = Guid.NewGuid();
        var option3Id = Guid.NewGuid();
        var option1 = new FieldOption
        {
            Id = option1Id,
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-1",
            LabelEn = "Red",
        };
        var option2 = new FieldOption
        {
            Id = option2Id,
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-2",
            LabelEn = "Green",
        };
        var option3 = new FieldOption
        {
            Id = option3Id,
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-3",
            LabelEn = "Blue",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { version });
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(version.Id)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption> { option1, option2, option3 });
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        // Full reorder, same 3 labels, no growth/shrink: "Red\nGreen\nBlue" -> "Blue\nGreen\nRed".
        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "Label",
            null,
            null,
            null,
            true,
            "Blue\nGreen\nRed",
            0,
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        // opt-1 relabeled Red -> Blue IN PLACE -- same Id, not a new row and
        // not the row that used to hold "Blue".
        option1.Id.Should().Be(option1Id);
        option1.LabelEn.Should().Be("Blue");
        // opt-3 relabeled Blue -> Red IN PLACE -- same Id.
        option3.Id.Should().Be(option3Id);
        option3.LabelEn.Should().Be("Red");
        // opt-2 stayed in the same position ("Green" both before and after),
        // so it is untouched in both label and Id.
        option2.Id.Should().Be(option2Id);
        option2.LabelEn.Should().Be("Green");
        _fieldOptions.Received(1).Update(option1);
        _fieldOptions.Received(1).Update(option2);
        _fieldOptions.Received(1).Update(option3);
        // Matching-by-Key succeeds for all 3 desired options -- a pure
        // reorder never surfaces the surplus or add branches.
        _fieldOptions.DidNotReceiveWithAnyArgs().DeleteRange(default!);
        await _fieldOptions.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, default);
    }

    // Finding 1 (tail-surplus path), refined by fix round 2: shrinking the
    // option count must DEACTIVATE (never soft-delete via DeleteRange) only
    // the keys beyond the new desired count, and never touch (or re-add)
    // the keys that are still wanted. Soft-deleting here would leave the
    // row IsDeleted=true but still occupying its (FieldVersionId, Key) slot
    // in the unfiltered unique index -- reintroducing that same Key on a
    // LATER edit would then throw a DbUpdateException, since the row is
    // invisible to GetByVersionIdsAsync (which filters !IsDeleted) and so
    // gets treated as brand-new and re-inserted into an occupied slot.
    [Fact]
    public async Task Handle_ShouldDeactivateTailSurplus_WhenOptionCountShrinks()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "position",
            LabelEn = "Position",
            ValueType = CustomFieldValueType.Select,
            Options = "Old1\nOld2\nOld3",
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
        var version = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldDefinitionId = twin.Id,
            VersionNumber = 1,
            ValueType = CustomFieldValueType.Select,
            Status = FieldVersionStatus.Published,
        };
        var option1 = new FieldOption
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-1",
            LabelEn = "Old1",
        };
        var option2 = new FieldOption
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-2",
            LabelEn = "Old2",
        };
        var option3 = new FieldOption
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-3",
            LabelEn = "Old3",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { version });
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(version.Id)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption> { option1, option2, option3 });
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "Label",
            null,
            null,
            null,
            true,
            "New1",
            0,
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        option2.Status.Should().Be(FieldOptionStatus.Deactivated);
        option3.Status.Should().Be(FieldOptionStatus.Deactivated);
        _fieldOptions.Received(1).Update(option1);
        _fieldOptions
            .Received(1)
            .Update(
                Arg.Is<FieldOption>(o => o == option2 && o.Status == FieldOptionStatus.Deactivated)
            );
        _fieldOptions
            .Received(1)
            .Update(
                Arg.Is<FieldOption>(o => o == option3 && o.Status == FieldOptionStatus.Deactivated)
            );
        _fieldOptions.DidNotReceiveWithAnyArgs().DeleteRange(default!);
        await _fieldOptions.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, default);
    }

    // Fix round 2 (the residual bug this round closes): proves the TWO-EDIT
    // reproduction is gone, not just the within-one-edit case. Step 1 shrinks
    // a 3-option Select field to 1, deactivating the 2 surplus rows in place
    // (never DeleteRange -- see the test above). Step 2 is a SEPARATE Handle
    // call simulating a later user edit that grows the same field back to 3
    // options, reusing the SAME Key set. Because the surplus rows were only
    // deactivated (not soft-deleted), they're still visible to this second
    // GetByVersionIdsAsync call, so the ordinary match-by-Key branch finds
    // them, flips them back to Active, and preserves their original Id --
    // no new row is minted for an already-occupied (FieldVersionId, Key)
    // slot, so AddRangeAsync must not be called at all in step 2. Before the
    // fix, the surplus rows would have been invisible on this second load
    // (soft-deleted == IsDeleted=true, filtered out of GetByVersionIdsAsync),
    // so the reconcile would have treated "opt-2"/"opt-3" as brand-new and
    // tried to AddRangeAsync fresh rows into slots the soft-deleted rows
    // still physically occupy in the unfiltered unique index --
    // DbUpdateException on SaveChangesAsync in the real database.
    [Fact]
    public async Task Handle_ShouldReactivateDeactivatedOptions_WhenSameKeyReintroducedOnLaterEdit()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "position",
            LabelEn = "Position",
            ValueType = CustomFieldValueType.Select,
            Options = "Old1\nOld2\nOld3",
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
        var version = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldDefinitionId = twin.Id,
            VersionNumber = 1,
            ValueType = CustomFieldValueType.Select,
            Status = FieldVersionStatus.Published,
        };
        var option1Id = Guid.NewGuid();
        var option2Id = Guid.NewGuid();
        var option3Id = Guid.NewGuid();
        var option1 = new FieldOption
        {
            Id = option1Id,
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-1",
            LabelEn = "Old1",
        };
        var option2 = new FieldOption
        {
            Id = option2Id,
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-2",
            LabelEn = "Old2",
        };
        var option3 = new FieldOption
        {
            Id = option3Id,
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-3",
            LabelEn = "Old3",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { version });
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        // Step 1: shrink 3 options down to 1. Existing = all 3, all Active.
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(version.Id)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption> { option1, option2, option3 });

        var shrinkCommand = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "Label",
            null,
            null,
            null,
            true,
            "New1",
            0,
            true
        );

        var shrinkResult = await _handler.Handle(shrinkCommand, CancellationToken.None);

        shrinkResult.IsSuccess.Should().BeTrue();
        _fieldOptions
            .Received(1)
            .Update(
                Arg.Is<FieldOption>(o => o == option2 && o.Status == FieldOptionStatus.Deactivated)
            );
        _fieldOptions
            .Received(1)
            .Update(
                Arg.Is<FieldOption>(o => o == option3 && o.Status == FieldOptionStatus.Deactivated)
            );
        _fieldOptions.DidNotReceiveWithAnyArgs().DeleteRange(default!);
        option2.Status.Should().Be(FieldOptionStatus.Deactivated);
        option3.Status.Should().Be(FieldOptionStatus.Deactivated);
        option2.Id.Should().Be(option2Id);
        option3.Id.Should().Be(option3Id);

        // Step 2: a SEPARATE Handle call (later user edit) grows the SAME
        // field back to 3 options. GetByVersionIdsAsync now returns the
        // still-Active option1 PLUS the 2 now-Deactivated option2/option3
        // from step 1 (same instances, same original Ids) -- this is the
        // "existing options this time" the real repository would return,
        // since Deactivated rows are NOT IsDeleted and stay visible.
        _fieldOptions.ClearReceivedCalls();
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(version.Id)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption> { option1, option2, option3 });

        var growCommand = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "Label",
            null,
            null,
            null,
            true,
            "New1\nNew2\nNew3",
            0,
            true
        );

        var growResult = await _handler.Handle(growCommand, CancellationToken.None);

        growResult.IsSuccess.Should().BeTrue();
        // All 3 are matched-by-Key updates, not new inserts -- the whole
        // point of the fix.
        _fieldOptions.Received(1).Update(option1);
        _fieldOptions.Received(1).Update(option2);
        _fieldOptions.Received(1).Update(option3);
        option1.Status.Should().Be(FieldOptionStatus.Active);
        option2.Status.Should().Be(FieldOptionStatus.Active);
        option3.Status.Should().Be(FieldOptionStatus.Active);
        // Original Ids preserved throughout -- no fresh Guid was minted for
        // the reintroduced keys.
        option2.Id.Should().Be(option2Id);
        option3.Id.Should().Be(option3Id);
        _fieldOptions.DidNotReceiveWithAnyArgs().DeleteRange(default!);
        await _fieldOptions.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, default);
    }

    // Finding 3, refined by fix round 2: the non-Select branch must end
    // with zero ACTIVE FieldOption rows -- desiredOptions is empty, so
    // every pre-existing row (stale data from before a ValueType change,
    // or any other reason a non-Select field carries option rows) falls
    // into the surplus and is DEACTIVATED (not soft-deleted -- see the
    // shrink test above for why DeleteRange would reproduce the original
    // unique-constraint bug across a later edit).
    [Fact]
    public async Task Handle_ShouldDeactivateAllOptions_WhenFieldIsNotSelect()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Shirt Size",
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
        var version = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldDefinitionId = twin.Id,
            VersionNumber = 1,
            ValueType = CustomFieldValueType.Text,
            Status = FieldVersionStatus.Published,
        };
        var staleOption = new FieldOption
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-1",
            LabelEn = "Stale",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { version });
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(version.Id)),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption> { staleOption });
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "Shirt Size",
            null,
            null,
            null,
            false,
            null,
            0,
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        staleOption.Status.Should().Be(FieldOptionStatus.Deactivated);
        _fieldOptions
            .Received(1)
            .Update(
                Arg.Is<FieldOption>(o =>
                    o == staleOption && o.Status == FieldOptionStatus.Deactivated
                )
            );
        _fieldOptions.DidNotReceiveWithAnyArgs().DeleteRange(default!);
        await _fieldOptions.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, default);
    }

    // Finding 4: Placeholder mirrors onto the VERSION, not the definition
    // (FieldDefinition has no Placeholder properties at all). The prior
    // test that reached this branch passed null/null and never asserted
    // the mirrored values -- prove both properties actually move.
    [Fact]
    public async Task Handle_ShouldMirrorPlaceholders_OntoPublishedVersion()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
            PlaceholderEn = "Old placeholder",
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
        var version = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldDefinitionId = twin.Id,
            VersionNumber = 1,
            ValueType = CustomFieldValueType.Text,
            Status = FieldVersionStatus.Published,
            PlaceholderEn = "Old placeholder",
            PlaceholderAr = "نص قديم",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { version });
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption>());
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            "New placeholder",
            "نص جديد",
            false,
            null,
            0,
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        version.PlaceholderEn.Should().Be("New placeholder");
        version.PlaceholderAr.Should().Be("نص جديد");
        _fieldVersions.Received(1).Update(version);
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenNoTwinExists()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
            ValueType = CustomFieldValueType.Text,
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions
            .GetByIdAsync(customField.Id, Arg.Any<CancellationToken>())
            .Returns((FieldDefinition?)null);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            null,
            null,
            false,
            null,
            0,
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _fieldDefinitions.DidNotReceiveWithAnyArgs().Update(default!);
        _fieldOptions.DidNotReceiveWithAnyArgs().DeleteRange(default!);
        // Finding 5: prove the handler actually bailed before touching the
        // version/options mirror at all, not just before the definition Update.
        await _fieldVersions.DidNotReceiveWithAnyArgs().GetByDefinitionIdsAsync(default!, default);
        await _fieldOptions.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, default);
    }

    // Finding 6a: a twin with only Draft versions (no Published version)
    // must still mirror the definition-level fields, but the version/
    // options half of the mirror is skipped entirely rather than failing
    // the whole request.
    [Fact]
    public async Task Handle_ShouldSkipVersionMirror_WhenNoPublishedVersionExists()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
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
        var draftVersion = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldDefinitionId = twin.Id,
            VersionNumber = 1,
            ValueType = CustomFieldValueType.Text,
            Status = FieldVersionStatus.Draft,
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { draftVersion });
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            null,
            null,
            false,
            null,
            0,
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        twin.LabelEn.Should().Be("New Label");
        _fieldDefinitions.Received(1).Update(twin);
        _fieldVersions.DidNotReceiveWithAnyArgs().Update(default!);
        await _fieldOptions.DidNotReceiveWithAnyArgs().GetByVersionIdsAsync(default!, default);
        await _fieldOptions.DidNotReceiveWithAnyArgs().AddRangeAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldRefuse_WhenAnOpenDraftExistsAlongsideThePublishedVersion()
    {
        // A live edit here writes onto `publishedVersion` (see the passing test above), never onto an
        // open draft -- so it would be silently discarded the moment that draft published and demoted
        // the version this edit landed on. Refused outright, before any mutation.
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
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
        var publishedVersion = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldDefinitionId = twin.Id,
            VersionNumber = 1,
            ValueType = CustomFieldValueType.Text,
            Status = FieldVersionStatus.Published,
        };
        var draftVersion = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldDefinitionId = twin.Id,
            VersionNumber = 2,
            ValueType = CustomFieldValueType.Text,
            Status = FieldVersionStatus.Draft,
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { publishedVersion, draftVersion });
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            null,
            null,
            false,
            null,
            0,
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Conflict);
        twin.LabelEn.Should().Be("Old Label");
        _fieldDefinitions.DidNotReceiveWithAnyArgs().Update(default!);
    }

    // Finding 6b: when two Published versions exist at different
    // VersionNumbers (should not happen under normal flow, but the handler
    // explicitly orders by VersionNumber descending), the handler must pick
    // the highest VersionNumber, not merely the first one returned.
    [Fact]
    public async Task Handle_ShouldPickHighestVersionNumber_WhenMultiplePublishedVersionsExist()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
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
        var olderVersion = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldDefinitionId = twin.Id,
            VersionNumber = 1,
            ValueType = CustomFieldValueType.Text,
            Status = FieldVersionStatus.Published,
            PlaceholderEn = "Older",
        };
        var newerVersion = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldDefinitionId = twin.Id,
            VersionNumber = 2,
            ValueType = CustomFieldValueType.Text,
            Status = FieldVersionStatus.Published,
            PlaceholderEn = "Newer",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        // Returned out of VersionNumber order on purpose -- the handler must
        // sort, not trust caller ordering or take the first element.
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion> { olderVersion, newerVersion });
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption>());
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            "Updated placeholder",
            null,
            false,
            null,
            0,
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        newerVersion.PlaceholderEn.Should().Be("Updated placeholder");
        olderVersion.PlaceholderEn.Should().Be("Older"); // untouched
        _fieldVersions.Received(1).Update(newerVersion);
        _fieldVersions.DidNotReceive().Update(olderVersion);
        await _fieldOptions
            .Received(1)
            .GetByVersionIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids.Contains(newerVersion.Id) && !ids.Contains(olderVersion.Id)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    // Wave 5 row 5.2: FieldGroupId lives ONLY on the FieldDefinition twin. Update uses
    // full-replace semantics for every field on this command -- these tests pin that
    // FieldGroupId follows the same rule: a request with no FieldGroupId CLEARS the
    // assignment (does not leave it alone), same as LabelAr/Options/ValidatorKind.

    [Fact]
    public async Task Handle_ShouldSetTwinFieldGroupId_WhenFieldGroupIdIsValid()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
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
        var groupId = Guid.NewGuid();
        var group = new FieldGroup
        {
            Id = groupId,
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();
        _idEncryption.TryDecrypt("encrypted-group-id").Returns(groupId);
        _fieldGroups.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            null,
            null,
            false,
            null,
            5,
            false,
            FieldGroupId: "encrypted-group-id"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        twin.FieldGroupId.Should().Be(groupId);
    }

    [Fact]
    public async Task Handle_ShouldClearTwinFieldGroupId_WhenRequestOmitsFieldGroupId()
    {
        // Full-replace semantics: a twin that was previously grouped must be ungrouped
        // by an update that doesn't resend the group id -- same as every other field.
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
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
            FieldGroupId = Guid.NewGuid(),
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            null,
            null,
            false,
            null,
            5,
            false
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        twin.FieldGroupId.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenFieldGroupBelongsToAnotherTenant()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
            ValueType = CustomFieldValueType.Text,
        };
        var groupId = Guid.NewGuid();
        var otherTenantGroup = new FieldGroup
        {
            Id = groupId,
            TenantId = Guid.NewGuid(),
            EntityTypeKey = "contacts.person",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();
        _idEncryption.TryDecrypt("encrypted-group-id").Returns(groupId);
        _fieldGroups.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(otherTenantGroup);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            null,
            null,
            false,
            null,
            5,
            false,
            FieldGroupId: "encrypted-group-id"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenFieldGroupEntityTypeDoesNotMatch()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
            ValueType = CustomFieldValueType.Text,
        };
        var groupId = Guid.NewGuid();
        var wrongTypeGroup = new FieldGroup
        {
            Id = groupId,
            TenantId = _tenantId,
            EntityTypeKey = "contacts.organization",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();
        _idEncryption.TryDecrypt("encrypted-group-id").Returns(groupId);
        _fieldGroups.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(wrongTypeGroup);

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            null,
            null,
            false,
            null,
            5,
            false,
            FieldGroupId: "encrypted-group-id"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Fix round 1 (I-2, T-5): a caller-supplied FieldGroupId has nowhere to be stored when
    // no FieldDefinition twin exists yet (CustomField itself carries no such column) -- the
    // handler must fail loudly rather than silently succeed with 204 having persisted
    // nothing the caller asked for. Both twin-is-null branches are covered: group supplied
    // (must error, nothing saved) and group omitted (must still succeed exactly as before,
    // since every OTHER field in this path is copied from `entity`, which is unaffected by
    // the twin's absence).

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenFieldGroupIdSuppliedButNoTwinExists()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
            ValueType = CustomFieldValueType.Text,
        };
        var groupId = Guid.NewGuid();
        var group = new FieldGroup
        {
            Id = groupId,
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();
        _idEncryption.TryDecrypt("encrypted-group-id").Returns(groupId);
        _fieldGroups.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);
        // No twin configured -- GetByIdAsync on _fieldDefinitions returns null (NSubstitute default).

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            null,
            null,
            false,
            null,
            5,
            false,
            FieldGroupId: "encrypted-group-id"
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        // Nothing was persisted -- the caller must be able to trust that a failed request
        // never silently drops the group assignment it explicitly asked for.
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        customField.LabelEn.Should().Be("Old Label"); // unchanged in memory too
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenFieldGroupIdOmittedAndNoTwinExists()
    {
        // Regression guard for the pre-existing silent-skip convention: omitting FieldGroupId
        // entirely must still behave exactly as it did before this fix round -- a twin-less
        // field's OTHER edits (label, etc.) succeed even though nothing mirrors to a twin.
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
            ValueType = CustomFieldValueType.Text,
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();
        // No twin configured, and no FieldGroupId supplied.

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id),
            "New Label",
            null,
            null,
            null,
            false,
            null,
            5,
            false
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        customField.LabelEn.Should().Be("New Label");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        _fieldDefinitions.DidNotReceiveWithAnyArgs().Update(default!);
    }

    // -- Tier 1 field-level security, ruling R6, the UPDATE half (slice 4) ------
    //
    // Same reasoning as CreateCustomFieldCommandHandlerTests' equivalent block, and it
    // must be pinned here too: guarding create alone would leave the identical
    // unsavable-record combination reachable by restricting the field first and marking
    // it required on a later edit.

    private Entity ExistingField(bool required = false) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
            ValueType = CustomFieldValueType.Text,
            IsRequired = required,
        };

    [Fact]
    public async Task Handle_ShouldReject_WhenTheEditWouldMakeTheFieldRequiredAndItIsAlreadyRestrictedElsewhere()
    {
        var existing = ExistingField(required: false);
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(existing.Id);
        _repository.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();
        _entityTypes
            .Get("contacts.person")
            .Returns(
                new EntityTypeItem("contacts.person", "Contacts", "Person", "شخص", "person-profiles")
            );
        _fieldRestrictions
            .GetFieldsRestrictedByAnyoneAsync("person-profiles", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "shirt_size" });

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(existing.Id),
            "New Label",
            null,
            null,
            null,
            true,
            null,
            5,
            false
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        // Rejected before any mutation -- the label edit bundled into the same request
        // must not partially apply.
        existing.LabelEn.Should().Be("Old Label");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenMakingItRequired_AndNothingRestrictsThisKey()
    {
        var existing = ExistingField(required: false);
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(existing.Id);
        _repository.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();
        _entityTypes
            .Get("contacts.person")
            .Returns(
                new EntityTypeItem("contacts.person", "Contacts", "Person", "شخص", "person-profiles")
            );
        _fieldRestrictions
            .GetFieldsRestrictedByAnyoneAsync("person-profiles", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "some_other_field" });

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(existing.Id),
            "New Label",
            null,
            null,
            null,
            true,
            null,
            5,
            false
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.IsRequired.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldNotCheckRestrictions_WhenTheEditLeavesTheFieldNotRequired()
    {
        var existing = ExistingField(required: false);
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(existing.Id);
        _repository.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(existing.Id),
            "New Label",
            null,
            null,
            null,
            false,
            null,
            5,
            false
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _fieldRestrictions
            .DidNotReceiveWithAnyArgs()
            .GetFieldsRestrictedByAnyoneAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldSkipTheCheck_WhenTheEntityTypeResourceCannotBeResolved()
    {
        var existing = ExistingField(required: false);
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(existing.Id);
        _repository.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();
        _entityTypes.Get("contacts.person").Returns((EntityTypeItem?)null);

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(existing.Id),
            "New Label",
            null,
            null,
            null,
            true,
            null,
            5,
            false
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _fieldRestrictions
            .DidNotReceiveWithAnyArgs()
            .GetFieldsRestrictedByAnyoneAsync(default!, default);
    }

    // ── Wave 5 row 5.3 reverse guards (rulings R6 direction 2, and R15) ─────────────────────────
    //
    // Both directions of an invariant must be guarded or it is bypassable by ordering the edits, which
    // is what Tier 1's own R6 comment says about its pair. Slice 5 refuses creating a rule that
    // conflicts with a field's flags; these refuse changing the flags to conflict with a rule.

    private static readonly Guid ReverseFieldId = Guid.Parse(
        "ffffffff-0000-0000-0000-000000000001"
    );

    private Entity ArrangeField(
        bool isRequired = false,
        bool isActive = true,
        string key = "reason"
    )
    {
        var field = new Entity
        {
            Id = ReverseFieldId,
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = key,
            LabelEn = "Reason",
            ValueType = CustomFieldValueType.Text,
            IsRequired = isRequired,
            IsActive = isActive,
        };
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(field.Id);
        _repository.GetByIdAsync(field.Id, Arg.Any<CancellationToken>()).Returns(field);
        _repository
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { field });
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();
        return field;
    }

    private void ArrangeRules(params (string Target, string Operand)[] rules) =>
        _visibilityRules
            .LoadAsync(
                Arg.Any<IReadOnlyList<Entity>>(),
                Arg.Any<IReadOnlyDictionary<Guid, FieldVersion>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                rules
                    .Select(r => new FieldVisibilityRuleInput(
                        r.Target,
                        "{\"version\":1,\"visibleWhen\":{\"fieldKey\":\""
                            + r.Operand
                            + "\",\"operator\":\"equals\",\"value\":\"x\"}}",
                        0,
                        Guid.NewGuid()
                    ))
                    .ToList()
            );

    private UpdateCustomFieldCommand ReverseCommand(bool isRequired, bool isActive) =>
        new("enc", "Reason", null, null, null, isRequired, null, 0, isActive);

    [Fact]
    public async Task Handle_ShouldRefuseMakingARuleTargetRequired()
    {
        // R6 reverse. A required field a rule can hide is a record the save path demands a value for and
        // the client cannot supply -- permanently unsavable. Slice 5 refuses the rule-first order; this
        // is the flag-first order.
        var field = ArrangeField(isRequired: false);
        ArrangeRules((Target: "reason", Operand: "status"));

        var result = await _handler.Handle(
            ReverseCommand(isRequired: true, isActive: true),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Validation);
        field.IsRequired.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowMakingAFieldRequired_WhenNoRuleTargetsIt()
    {
        ArrangeField(isRequired: false);
        ArrangeRules((Target: "other_field", Operand: "status"));

        var result = await _handler.Handle(
            ReverseCommand(isRequired: true, isActive: true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldRefuseDeactivatingAFieldUsedAsARuleCondition()
    {
        // RULING R15, and this was the gap in the original analysis. Deactivating a field removes it from
        // the definition set on BOTH paths, so a rule whose operand is deactivated can no longer resolve
        // a value -- and an unresolvable operand never satisfies a comparison, silently hiding every
        // field that depends on it. Deactivation is a one-flag, reversible, everyday user action, far
        // likelier than deletion, and the tolerant behaviour is invisible until a user reports a missing
        // field nobody can connect to a checkbox.
        var field = ArrangeField(key: "status", isActive: true);
        ArrangeRules((Target: "reason", Operand: "status"));

        var result = await _handler.Handle(
            ReverseCommand(isRequired: false, isActive: false),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        field.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldAllowDeactivating_WhenNoRuleDependsOnTheField()
    {
        ArrangeField(key: "status", isActive: true);
        ArrangeRules((Target: "reason", Operand: "region"));

        var result = await _handler.Handle(
            ReverseCommand(isRequired: false, isActive: false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldNotQueryRules_WhenNeitherFlagMovesDangerously()
    {
        // The guard is gated on the flags actually CHANGING in the risky direction, so an ordinary label
        // edit costs no rule query. Also proves the gate is on the transition rather than the value: a
        // field that is already required stays editable.
        ArrangeField(isRequired: true, isActive: true);

        var result = await _handler.Handle(
            ReverseCommand(isRequired: true, isActive: true),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _visibilityRules
            .DidNotReceive()
            .LoadAsync(
                Arg.Any<IReadOnlyList<Entity>>(),
                Arg.Any<IReadOnlyDictionary<Guid, FieldVersion>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    // -- Wave 6 ruling R10: the classification write path ---------------------------------------

    private static UpdateCustomFieldCommand ClassificationCommand(
        string encryptedId,
        FieldSensitivity sensitivity,
        bool isExportable
    ) =>
        new(
            encryptedId,
            "Label",
            null,
            null,
            null,
            false,
            null,
            0,
            true,
            Sensitivity: sensitivity,
            IsExportable: isExportable
        );

    [Fact]
    public async Task Handle_ShouldPersistTheRequestedClassificationOnTheLiveRow()
    {
        var id = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "medical_note",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.None,
            IsExportable = true,
        };
        _idEncryption.TryDecrypt("enc").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var result = await _handler.Handle(
            ClassificationCommand("enc", FieldSensitivity.Restricted, false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        entity.Sensitivity.Should().Be(FieldSensitivity.Restricted);
        entity.IsExportable.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldMirrorTheClassificationOntoTheTwin()
    {
        // A classification that applied only to the live row would make the exporter's answer depend
        // on which of the two tables it happened to read -- and the twin is the one the definition
        // model is migrating toward.
        var id = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "medical_note",
            ValueType = CustomFieldValueType.Text,
        };
        var twin = new FieldDefinition
        {
            Id = id,
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            StableKey = "medical_note",
            LabelEn = "Medical note",
            Sensitivity = FieldSensitivity.None,
            IsExportable = true,
        };
        _idEncryption.TryDecrypt("enc").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _fieldDefinitions.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(twin);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        var result = await _handler.Handle(
            ClassificationCommand("enc", FieldSensitivity.Confidential, false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        twin.Sensitivity.Should().Be(FieldSensitivity.Confidential);
        twin.IsExportable.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldReplaceTheClassification_NotMergeIt()
    {
        // Full-replace semantics, like every other property on this command. Asserted in the
        // direction that loses information: a field a user had marked Restricted and
        // non-exportable must come back to None/true when the request says so, or an edit form
        // could never undo a classification.
        var id = Guid.NewGuid();
        var entity = new Entity
        {
            Id = id,
            TenantId = _tenantId,
            EntityTypeKey = "contacts.person",
            Key = "medical_note",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.Restricted,
            IsExportable = false,
        };
        _idEncryption.TryDecrypt("enc").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(entity);
        _currentUser.TenantId.Returns(_tenantId);
        GrantDefinitionPermissions();

        await _handler.Handle(
            ClassificationCommand("enc", FieldSensitivity.None, true),
            CancellationToken.None
        );

        entity.Sensitivity.Should().Be(FieldSensitivity.None);
        entity.IsExportable.Should().BeTrue();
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
        var command = Command();
        var decryptedGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _currentUser.TenantId.Returns((Guid?)null);
        // Deliberately NOT calling GrantDefinitionPermissions().

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }
}
