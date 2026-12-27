using System.Text.Json;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;
using ValueEntity = CustomFields.Domain.Entities.CustomFieldValue;

public sealed class SaveEntityCustomFieldValuesCommandHandlerTests
{
    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _existence =
        Substitute.For<IEntityExistenceRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IFieldVersionRepository _fieldVersions =
        Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions =
        Substitute.For<IFieldOptionRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues =
        Substitute.For<IEntityFieldValueRepository>();
    private readonly IEntityFieldValueOptionRepository _entityFieldValueOptions =
        Substitute.For<IEntityFieldValueOptionRepository>();

    // Real registry + real handlers (not mocked): Task 7 rewires the handler onto
    // IValueTypeHandlerRegistry, so this file's whole point is verifying the
    // rewired handler still produces the exact same outcomes it did with the old
    // inline switch statements. Mocking _registry.Get(...).Validate(...) would just
    // re-assert "the handler calls what I told it to call" and defeat that purpose.
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly IFieldVisibilityRuleLoader _visibilityRules =
        Substitute.For<IFieldVisibilityRuleLoader>();
    private readonly SaveEntityCustomFieldValuesCommandHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid FieldId = Guid.NewGuid();

    public SaveEntityCustomFieldValuesCommandHandlerTests()
    {
        _registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
                new NumberValueTypeHandler(_l),
                new BooleanValueTypeHandler(_l),
                new DateValueTypeHandler(_l),
                new SelectValueTypeHandler(_l),
                new MultiSelectValueTypeHandler(_l),
            }
        );

        _handler = new SaveEntityCustomFieldValuesCommandHandler(
            _definitions,
            _values,
            _entityTypes,
            _existence,
            _currentUser,
            _idEncryption,
            _unitOfWork,
            _l,
            _fieldVersions,
            _fieldOptions,
            _entityFieldValues,
            _entityFieldValueOptions,
            _registry,
            NullLogger<SaveEntityCustomFieldValuesCommandHandler>.Instance,
            new CustomFieldRestrictionResolver(
                _currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            _visibilityRules,
            // The REAL evaluator, not a substitute: it is a pure function with no dependencies, so
            // substituting it would only let these tests pass against a fiction. The rules it is fed
            // are what the tests control.
            new FieldVisibilityEvaluator()
        );

        _entityTypes
            .Get("contacts.person")
            .Returns(
                new EntityTypeItem(
                    "contacts.person",
                    "Contacts",
                    "Party Person",
                    "الشخص",
                    "person-profiles"
                )
            );
        _currentUser.HasPermission("person-profiles.update").Returns(true);
        _currentUser.TenantId.Returns(TenantId);
        _currentUser.EffectiveTenantId.Returns(TenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(OwnerId);
        _existence
            .ExistsAsync("contacts.person", OwnerId, TenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        // Dual-write defaults shared by every pre-existing (old-shape-only) test in
        // this file: no FieldVersion twin, no FieldOption rows, no EntityFieldValue
        // rows. The handler now calls these three repositories unconditionally
        // before its per-definition loop (Task 5's dual-write change), so every test
        // that reaches that point -- not just the dual-write tests below -- needs a
        // safe default or it NREs on an unconfigured substitute. "No twin" also
        // matches the handler's own documented behavior for a definition created
        // before this wave shipped: dual-write is skipped, old-shape save proceeds.
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption>());
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());
        // Wave 3.1 Task 8: default "no prior MultiSelect child rows" -- same
        // "safe default so unrelated tests don't NRE on an unconfigured
        // substitute" reasoning as the three repositories immediately above.
        _entityFieldValueOptions
            .GetByEntityFieldValueIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<EntityFieldValueOption>());
    }

    private static SaveEntityCustomFieldValuesCommand Command(Dictionary<string, object?> values) =>
        new("contacts.person", "encrypted-owner-id", values);

    /// <summary>
    /// Registers a single active definition (fresh Id per test, unlike the static
    /// FieldId used by the file's older tests) with no stored CustomFieldValue row
    /// yet -- the dual-write "create" path. FieldVersion/FieldOption/EntityFieldValue
    /// stay on the constructor's "no twin" defaults unless the test overrides them.
    /// </summary>
    private void SetUpDefinition(
        Guid definitionId,
        CustomFieldValueType type,
        string? options = null,
        bool required = false
    )
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = definitionId,
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = type,
                        IsRequired = required,
                        IsActive = true,
                        Options = options,
                    },
                }
            );
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());
    }

    /// <summary>
    /// Same as SetUpDefinition, but a CustomFieldValue row already exists for this
    /// definition (Id = existingValueId) -- the dual-write "update in place" path.
    /// </summary>
    private void SetUpExistingCustomFieldValue(
        Guid definitionId,
        Guid existingValueId,
        CustomFieldValueType type,
        string? options = null
    )
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = definitionId,
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = type,
                        IsActive = true,
                        Options = options,
                    },
                }
            );
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(
                new List<ValueEntity>
                {
                    new()
                    {
                        Id = existingValueId,
                        CustomFieldId = definitionId,
                        ValueText = "original",
                    },
                }
            );
    }

    /// <summary>
    /// Builds a save command for the single "shirt_size" key used by
    /// SetUpDefinition/SetUpExistingCustomFieldValue above, carrying whichever one
    /// scalar the calling test needs (raw CLR values, same as every other command
    /// builder in this file -- these tests exercise the handler's own value
    /// handling, not JsonElement unwrapping, which is already covered elsewhere).
    /// </summary>
    private static SaveEntityCustomFieldValuesCommand ValidCommand(
        decimal? numberValue = null,
        string? selectValue = null,
        string? textValue = null
    )
    {
        object? scalar = numberValue is not null
            ? numberValue
            : (object?)(selectValue ?? textValue);
        return Command(new() { ["shirt_size"] = scalar });
    }

    private Entity TextField(bool required = false) =>
        new()
        {
            Id = FieldId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Shirt Size",
            ValueType = CustomFieldValueType.Text,
            IsRequired = required,
            IsActive = true,
        };

    private Entity DateField(bool required = false) =>
        new()
        {
            Id = FieldId,
            EntityTypeKey = "contacts.person",
            Key = "birthday",
            LabelEn = "Birthday",
            ValueType = CustomFieldValueType.Date,
            IsRequired = required,
            IsActive = true,
        };

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.Get("bogus.type").Returns((EntityTypeItem?)null);

        var result = await _handler.Handle(
            new SaveEntityCustomFieldValuesCommand(
                "bogus.type",
                "encrypted-owner-id",
                new Dictionary<string, object?>()
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenCallerLacksUpdatePermission()
    {
        _currentUser.HasPermission("person-profiles.update").Returns(false);

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenOwnerRecordDoesNotExistInCallerTenant()
    {
        _existence
            .ExistsAsync("contacts.person", OwnerId, TenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenBodyContainsAnUnknownKey()
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField() });

        var result = await _handler.Handle(
            Command(new() { ["not_a_real_field"] = "x" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenRequiredFieldIsOmitted()
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: true) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task Handle_ShouldCreateNewValueRow_WhenNoneExistsYet()
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField() });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "M" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _values
            .Received(1)
            .AddAsync(
                Arg.Is<ValueEntity>(v =>
                    v.CustomFieldId == FieldId
                    && v.OwnerEntityId == OwnerId
                    && v.EntityTypeKey == "contacts.person"
                    && v.TenantId == TenantId
                    && v.ValueText == "M"
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldUpdateExistingRow_WithoutCreatingANewOne()
    {
        var existing = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = FieldId,
            ValueText = "S",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField() });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "L" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        existing.ValueText.Should().Be("L");
        await _values
            .DidNotReceive()
            .AddAsync(Arg.Any<ValueEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldClearExistingRowInPlace_WhenFieldOmittedAndNotRequired()
    {
        var existing = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = FieldId,
            ValueText = "S",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: false) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.ValueText.Should().BeNull();
        await _values
            .DidNotReceive()
            .AddAsync(Arg.Any<ValueEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldUpdateTenantScopedRow_WhenBothGlobalAndTenantScopedRowsExistForSameField()
    {
        var globalRow = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = FieldId,
            TenantId = null,
            ValueText = "GLOBAL-DEFAULT",
        };
        var tenantRow = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = FieldId,
            TenantId = TenantId,
            ValueText = "S",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField() });
        // Both a global (TenantId == null) row and a tenant-scoped row exist for the
        // same CustomFieldId. This is legal: the unique index is on (TenantId,
        // EntityTypeKey, OwnerEntityId, CustomFieldId) and a NULL TenantId doesn't
        // collide with a non-null one, and the global tenant filter
        // (TenantId == null || TenantId == CurrentTenantId) makes both rows visible
        // to this tenant-scoped caller. A bare .ToDictionary(v => v.CustomFieldId)
        // would throw ArgumentException the moment both rows are read together.
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { globalRow, tenantRow });

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "L" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        tenantRow.ValueText.Should().Be("L");
        globalRow.ValueText.Should().Be("GLOBAL-DEFAULT");
        await _values
            .DidNotReceive()
            .AddAsync(Arg.Any<ValueEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectSelectValue_NotInAllowedOptions()
    {
        var selectField = new Entity
        {
            Id = FieldId,
            EntityTypeKey = "contacts.person",
            Key = "size",
            LabelEn = "Size",
            ValueType = CustomFieldValueType.Select,
            Options = "S\nM\nL",
            IsActive = true,
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { selectField });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["size"] = "XXL" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectNumberValue_WhenNotParseable()
    {
        var numberField = new Entity
        {
            Id = FieldId,
            EntityTypeKey = "contacts.person",
            Key = "age",
            LabelEn = "Age",
            ValueType = CustomFieldValueType.Number,
            IsActive = true,
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { numberField });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["age"] = "not-a-number" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldStoreBooleanValue_OnTheBooleanColumn()
    {
        var boolField = new Entity
        {
            Id = FieldId,
            EntityTypeKey = "contacts.person",
            Key = "is_captain",
            LabelEn = "Is Captain",
            ValueType = CustomFieldValueType.Boolean,
            IsActive = true,
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { boolField });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        await _handler.Handle(Command(new() { ["is_captain"] = true }), CancellationToken.None);

        await _values
            .Received(1)
            .AddAsync(
                Arg.Is<ValueEntity>(v => v.ValueBoolean == true && v.ValueText == null),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldRejectValue_WhenJsonBodyValueIsAnArrayOrObject()
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField() });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        using var doc = JsonDocument.Parse("[1,2,3]");

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = doc.RootElement }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStoreDateValue_OnTheDateOnlyColumn()
    {
        // Wave 3.1 Task 6 (ruling R6): Date now writes ValueDateOnly, not
        // ValueDate -- ValueDate is DateTime's column now (Task 7). A fresh
        // Date save must leave ValueDate null, not just leave ValueDateOnly
        // populated -- see DateValueTypeHandlerTests's own Write test for
        // the handler-level version of this same assertion.
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { DateField() });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["birthday"] = "2025-06-15T00:00:00Z" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _values
            .Received(1)
            .AddAsync(
                Arg.Is<ValueEntity>(v =>
                    v.ValueDateOnly == new DateOnly(2025, 6, 15) && v.ValueDate == null
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldRejectDateValue_WhenNotParseable()
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { DateField() });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["birthday"] = "not-a-date" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenRequiredTextFieldIsEmptyString()
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: true) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenRequiredTextFieldIsWhitespaceOnly()
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: true) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "   " }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task Handle_ShouldAcceptEmptyString_WhenFieldIsNotRequired()
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: false) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    private Entity SelectField(bool required = false) =>
        new()
        {
            Id = FieldId,
            EntityTypeKey = "contacts.person",
            Key = "size",
            LabelEn = "Size",
            ValueType = CustomFieldValueType.Select,
            IsRequired = required,
            IsActive = true,
            Options = "Small\nMedium\nLarge",
        };

    [Fact]
    public async Task Handle_ShouldAcceptSelectValue_WithLeadingOrTrailingWhitespace()
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { SelectField() });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["size"] = " Medium " }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _values
            .Received(1)
            .AddAsync(
                Arg.Is<ValueEntity>(v => v.ValueText == "Medium"),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Regression guard carried forward from Tasks 3-6's reviews (Task 7 brief item
    /// 2): SelectValueTypeHandler.Validate(null, ...) fails on its own (no configured
    /// option is null/blank), unlike the old inline AssignScalar switch, whose Select
    /// case was only ever reached from inside an `if (scalar is not null)` guard --
    /// a null/omitted scalar short-circuited to "clear the row" before the switch
    /// ever ran. The rewire onto IValueTypeHandler MUST reproduce that short-circuit
    /// via handler.IsEmpty(scalar) gating Validate, or clearing an optional Select
    /// value regresses from "succeeds, row cleared" to "fails: not one of the
    /// allowed options".
    /// </summary>
    [Fact]
    public async Task Handle_ShouldClearExistingSelectValue_WhenFieldOmittedAndNotRequired()
    {
        var existing = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = FieldId,
            ValueText = "Medium",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { SelectField(required: false) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.ValueText.Should().BeNull();
        await _values
            .DidNotReceive()
            .AddAsync(Arg.Any<ValueEntity>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Same regression guard as the omission case above, but for an explicit
    /// JSON/CLR null submitted for the key rather than the key being absent from the
    /// body entirely -- both paths land on a null `scalar` and must both clear
    /// successfully rather than hit SelectValueTypeHandler.Validate(null, ...).
    /// </summary>
    [Fact]
    public async Task Handle_ShouldClearExistingSelectValue_WhenExplicitNullSubmittedAndNotRequired()
    {
        var existing = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = FieldId,
            ValueText = "Medium",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { SelectField(required: false) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });

        var result = await _handler.Handle(
            Command(new() { ["size"] = null }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        existing.ValueText.Should().BeNull();
        await _values
            .DidNotReceive()
            .AddAsync(Arg.Any<ValueEntity>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Pins the "Text" half of Task 7 review finding I-1 (blank-but-non-null
    /// behavior change, ruled ship-able and required -- see task-7-report.md's
    /// deviation section). OLD: a non-required Text field submitted "" stored the
    /// literal empty string on both CustomFieldValue and EntityFieldValue (the only
    /// short-circuit in AssignScalar was `scalar is null`, which "" doesn't match).
    /// NEW: handler.IsEmpty("") is true (same formula as the removed IsBlank), so the
    /// gate treats "" the same as null/omitted -- the value clears to null instead.
    /// Both shapes must show the clear, not the old literal "".
    /// </summary>
    [Fact]
    public async Task Handle_ShouldClearValue_WhenNonRequiredTextFieldSubmittedAsEmptyString()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var existing = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = definitionId,
            ValueText = "original",
        };
        var existingEfv = new EntityFieldValue
        {
            Id = existing.Id,
            FieldDefinitionId = definitionId,
            FieldVersionId = versionId,
            ValueText = "original",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = definitionId,
                        EntityTypeKey = "contacts.person",
                        Key = "shirt_size",
                        LabelEn = "Shirt Size",
                        ValueType = CustomFieldValueType.Text,
                        IsRequired = false,
                        IsActive = true,
                    },
                }
            );
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.Text,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue> { existingEfv });

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        existing.ValueText.Should().BeNull(); // NOT "" -- pins the behavior change, not the old literal store
        existingEfv.ValueText.Should().BeNull();
    }

    /// <summary>
    /// Pins the sharper half of I-1: for Select (and Number/Boolean/Date), OLD
    /// behavior wasn't "stores something different" -- it was an outright 400
    /// (Validate/TryParse against "" always failed), which under this handler's
    /// all-or-nothing single-SaveChangesAsync save rejected the WHOLE request and
    /// preserved every stored value. NEW: handler.IsEmpty("") gates Validate the same
    /// way it does for null, so this now returns 200 and commits the clear. Reviewed
    /// and ruled safe (task-7-review.md I-1): all 3 first-party frontend write paths
    /// already normalize "" -> null before submitting, so "" was never actually
    /// reaching this endpoint from a real client; this test exists so the next
    /// refactor can't silently flip it back to a 400 (or, worse, back to reaching
    /// SelectValueTypeHandler.Validate("") un-gated) without a test noticing.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldClearValue_WhenNonRequiredSelectFieldSubmittedAsEmptyString_InsteadOfValidationError()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var existing = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = definitionId,
            ValueText = "Medium",
        };
        var existingEfv = new EntityFieldValue
        {
            Id = existing.Id,
            FieldDefinitionId = definitionId,
            FieldVersionId = versionId,
            ValueText = "Medium",
            ValueOptionId = Guid.NewGuid(),
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = definitionId,
                        EntityTypeKey = "contacts.person",
                        Key = "size",
                        LabelEn = "Size",
                        ValueType = CustomFieldValueType.Select,
                        IsRequired = false,
                        IsActive = true,
                        Options = "Small\nMedium\nLarge",
                    },
                }
            );
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.Select,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue> { existingEfv });

        var result = await _handler.Handle(
            Command(new() { ["size"] = "" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue(); // OLD: 400 selectInvalidOption. NEW: clears successfully.
        existing.ValueText.Should().BeNull();
        existingEfv.ValueText.Should().BeNull();
        existingEfv.ValueOptionId.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldRejectSelectValue_WithDifferentCase()
    {
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { SelectField() });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["size"] = "medium" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldCreateEntityFieldValue_MirroringNewCustomFieldValue()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        SetUpDefinition(definitionId, CustomFieldValueType.Number);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.Number,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());

        CustomFieldValue? capturedOldRow = null;
        await _values.AddAsync(
            Arg.Do<CustomFieldValue>(v => capturedOldRow = v),
            Arg.Any<CancellationToken>()
        );
        EntityFieldValue? capturedNewRow = null;
        await _entityFieldValues.AddAsync(
            Arg.Do<EntityFieldValue>(v => capturedNewRow = v),
            Arg.Any<CancellationToken>()
        );

        await _handler.Handle(ValidCommand(numberValue: 42), CancellationToken.None);

        capturedOldRow.Should().NotBeNull();
        capturedNewRow.Should().NotBeNull();
        capturedNewRow!.Id.Should().Be(capturedOldRow!.Id); // C3: joined by Id
        capturedNewRow.FieldDefinitionId.Should().Be(definitionId);
        capturedNewRow.FieldVersionId.Should().Be(versionId);
        capturedNewRow.ValueNumber.Should().Be(42);
    }

    [Fact]
    public async Task Handle_ShouldWriteBothValueTextAndValueOptionId_ForResolvedSelectValue()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        SetUpDefinition(definitionId, CustomFieldValueType.Select, options: "Small\nMedium");
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.Select,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldOption>
                {
                    new()
                    {
                        Id = optionId,
                        FieldVersionId = versionId,
                        Key = "opt-2",
                        LabelEn = "Medium",
                    },
                }
            );
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());

        EntityFieldValue? captured = null;
        await _entityFieldValues.AddAsync(
            Arg.Do<EntityFieldValue>(v => captured = v),
            Arg.Any<CancellationToken>()
        );

        await _handler.Handle(ValidCommand(selectValue: "Medium"), CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.ValueText.Should().Be("Medium"); // D12: ValueText always written
        captured.ValueOptionId.Should().Be(optionId);
    }

    [Fact]
    public async Task Handle_ShouldWriteValueTextWithNullValueOptionId_ForUnmatchedSelectLabel()
    {
        // D12: the FieldOption set doesn't contain "Discontinued" (the field's
        // Options string was edited after the last FieldOption sync, D14) --
        // the value must NOT be lost.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        SetUpDefinition(
            definitionId,
            CustomFieldValueType.Select,
            options: "Small\nMedium\nDiscontinued"
        );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.Select,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldOption>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        FieldVersionId = versionId,
                        Key = "opt-1",
                        LabelEn = "Small",
                    },
                }
            );
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());

        EntityFieldValue? captured = null;
        await _entityFieldValues.AddAsync(
            Arg.Do<EntityFieldValue>(v => captured = v),
            Arg.Any<CancellationToken>()
        );

        await _handler.Handle(ValidCommand(selectValue: "Discontinued"), CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.ValueText.Should().Be("Discontinued");
        captured.ValueOptionId.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldUpdateExistingEntityFieldValueInPlace_JoinedById_NotCreateDuplicate()
    {
        // C3: joined to the OLD shape by Id, NOT by FieldDefinitionId. Row A and Row B
        // deliberately cross-wire Id vs FieldDefinitionId so a regressed
        // .GroupBy(v => v.FieldDefinitionId) lookup (the exact tenant-tie-break-style
        // shape the handler's own C3 comment warns against) would find and mutate the
        // WRONG row (Row B) instead of the Id-matched one (Row A) -- under a correct
        // Id-keyed lookup only Row A is touched.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var existingCustomFieldValueId = Guid.NewGuid();
        SetUpExistingCustomFieldValue(
            definitionId,
            existingCustomFieldValueId,
            CustomFieldValueType.Text
        );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.Text,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        var rowMatchedById = new EntityFieldValue
        {
            Id = existingCustomFieldValueId,
            FieldDefinitionId = Guid.NewGuid(),
            FieldVersionId = versionId,
            ValueText = "before-a",
        };
        var rowMatchedByDefinitionId = new EntityFieldValue
        {
            Id = Guid.NewGuid(),
            FieldDefinitionId = definitionId,
            FieldVersionId = versionId,
            ValueText = "should-not-change",
        };
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue> { rowMatchedById, rowMatchedByDefinitionId });
        var originalStamp = rowMatchedById.ConcurrencyStamp;

        await _handler.Handle(ValidCommand(textValue: "updated"), CancellationToken.None);

        rowMatchedById.ValueText.Should().Be("updated");
        rowMatchedById.ConcurrencyStamp.Should().Be(originalStamp); // D11: not regenerated on update
        rowMatchedByDefinitionId.ValueText.Should().Be("should-not-change"); // untouched
        await _entityFieldValues
            .DidNotReceive()
            .AddAsync(Arg.Any<EntityFieldValue>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSkipDualWrite_WhenNoFieldVersionTwinExists()
    {
        var definitionId = Guid.NewGuid();
        SetUpDefinition(definitionId, CustomFieldValueType.Text);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>()); // no twin
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());

        var result = await _handler.Handle(
            ValidCommand(textValue: "still saves the old shape"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue(); // old-shape save still succeeds
        await _values
            .Received(1)
            .AddAsync(Arg.Any<CustomFieldValue>(), Arg.Any<CancellationToken>());
        await _entityFieldValues
            .DidNotReceive()
            .AddAsync(Arg.Any<EntityFieldValue>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenSaveChangesThrowsUniqueConstraintViolation()
    {
        SetUpDefinition(Guid.NewGuid(), CustomFieldValueType.Text);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());
        var uniqueViolation = new DbUpdateException(
            "...",
            new Exception("UNIQUE constraint failed")
        );
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(uniqueViolation);
        _unitOfWork.IsUniqueConstraintViolation(uniqueViolation).Returns(true);

        var result = await _handler.Handle(ValidCommand(textValue: "x"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
    }

    /// <summary>
    /// The test above fabricates a SQLite-style inner-exception message ("UNIQUE
    /// constraint failed") that isn't tied to any real database provider. D17's
    /// catch-when predicate (SaveEntityCustomFieldValuesCommandHandler.cs:307-309)
    /// must also match the LITERAL wording each of the three supported providers
    /// actually produces on a unique-constraint violation -- this drives the SAME
    /// real handler catch block (not a re-implemented copy of the predicate) with
    /// each provider's real message text as the inner exception, so a future change
    /// to the predicate that breaks one provider's wording is caught here instead of
    /// silently reaching production as an unhandled 500 for that provider only.
    /// </summary>
    [Theory]
    [InlineData(
        "23505: duplicate key value violates unique constraint \"IX_EntityFieldValues_TenantId_EntityTypeKey_OwnerEntityId_FieldDefinitionId\""
    )] // PostgreSQL (Npgsql)
    [InlineData(
        "Violation of UNIQUE KEY constraint 'IX_EntityFieldValues_TenantId_EntityTypeKey_OwnerEntityId_FieldDefinitionId'. Cannot insert duplicate key in object 'dbo.EntityFieldValues'."
    )] // SQL Server
    [InlineData(
        "ORA-00001: unique constraint (SCHEMA.IX_ENTITYFIELDVALUES_TENANTID_ENTITYTYPEKEY_OWNERENTITYID_FIELDDEFINITIONID) violated"
    )] // Oracle
    public async Task Handle_ShouldReturnConflict_ForEachSupportedProvidersRealUniqueConstraintMessage(
        string providerInnerExceptionMessage
    )
    {
        SetUpDefinition(Guid.NewGuid(), CustomFieldValueType.Text);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());
        var providerViolation = new DbUpdateException(
            "An error occurred while saving the entity changes.",
            new Exception(providerInnerExceptionMessage)
        );
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(providerViolation);
        _unitOfWork
            .IsUniqueConstraintViolation(providerViolation)
            .Returns(call =>
                new CustomFields.Infrastructure.Persistence.CustomFieldsUnitOfWork(
                    null!
                ).IsUniqueConstraintViolation(call.Arg<Exception>())
            );

        var result = await _handler.Handle(ValidCommand(textValue: "x"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
    }

    [Fact]
    public async Task Handle_ShouldSkipDualWrite_WhenFieldVersionIsNotPublished()
    {
        // The handler filters versionsByDefinitionId to Status == Published before
        // picking a definition's "twin" -- a Draft (or Deprecated/Archived) FieldVersion
        // must NOT be treated as a live twin, even though one exists for this
        // definition. The old-shape save must still succeed normally.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        SetUpDefinition(definitionId, CustomFieldValueType.Text);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.Text,
                        Status = FieldVersionStatus.Draft, // not yet published
                    },
                }
            );

        var result = await _handler.Handle(
            ValidCommand(textValue: "old-shape-only"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _values
            .Received(1)
            .AddAsync(Arg.Any<CustomFieldValue>(), Arg.Any<CancellationToken>());
        await _entityFieldValues
            .DidNotReceive()
            .AddAsync(Arg.Any<EntityFieldValue>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldNotSwallowUnrelatedDbUpdateExceptions()
    {
        // Only a genuine uniqueness violation should be translated to Conflict -- any
        // other DbUpdateException (e.g. a real connectivity/constraint failure unrelated
        // to the dual-write's unique indexes) must still propagate, not be silently
        // mapped to the wrong error. Mirrors
        // CreateCustomFieldCommandHandlerTests.Handle_ShouldNotSwallowUnrelatedDbUpdateExceptions's
        // own negative case for the identical catch-when pattern.
        SetUpDefinition(Guid.NewGuid(), CustomFieldValueType.Text);
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldVersion>());

        var unrelatedFailure = new DbUpdateException(
            "An error occurred while saving the entity changes.",
            new Exception(
                "A network-related or instance-specific error occurred while establishing a connection to SQL Server."
            )
        );
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(unrelatedFailure);
        _unitOfWork.IsUniqueConstraintViolation(unrelatedFailure).Returns(false);

        var act = async () =>
            await _handler.Handle(ValidCommand(textValue: "x"), CancellationToken.None);

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Handle_ShouldNotMatchSelectOption_WhenLabelCasingDiffers()
    {
        // D14/ordinal: the option-label match in the dual-write is
        // StringComparison.Ordinal (case-sensitive) -- "Medium" (submitted, valid
        // against definition.Options so AssignScalar's own earlier ordinal validation
        // still accepts it) must NOT match a FieldOption whose LabelEn is "medium"
        // (lowercase). ValueText is still written (D12); only ValueOptionId stays null.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        SetUpDefinition(definitionId, CustomFieldValueType.Select, options: "Small\nMedium");
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.Select,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldOption>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        FieldVersionId = versionId,
                        Key = "opt-2",
                        LabelEn = "medium",
                    },
                }
            );

        EntityFieldValue? captured = null;
        await _entityFieldValues.AddAsync(
            Arg.Do<EntityFieldValue>(v => captured = v),
            Arg.Any<CancellationToken>()
        );

        await _handler.Handle(ValidCommand(selectValue: "Medium"), CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.ValueText.Should().Be("Medium");
        captured.ValueOptionId.Should().BeNull();
    }

    // ---- Wave 3.1 Task 8: MultiSelect's option-write seam (rulings R1, R5, R9) ----

    [Fact]
    public async Task Handle_ShouldCreateChildOptionRows_ForNewMultiSelectValue_InSelectionOrder_WithTenantMirrored()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var redId = Guid.NewGuid();
        var blueId = Guid.NewGuid();
        SetUpDefinition(
            definitionId,
            CustomFieldValueType.MultiSelect,
            options: "Red\nGreen\nBlue"
        );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.MultiSelect,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        // FieldOption.SortOrder (display order) is Red=1, Blue=3 -- deliberately the
        // OPPOSITE of the submitted selection order below, to prove child rows store
        // SELECTION order (R1), not FieldOption.SortOrder.
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldOption>
                {
                    new()
                    {
                        Id = redId,
                        FieldVersionId = versionId,
                        Key = "opt-1",
                        LabelEn = "Red",
                        SortOrder = 1,
                    },
                    new()
                    {
                        Id = blueId,
                        FieldVersionId = versionId,
                        Key = "opt-3",
                        LabelEn = "Blue",
                        SortOrder = 3,
                    },
                }
            );
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());

        EntityFieldValue? capturedEfv = null;
        await _entityFieldValues.AddAsync(
            Arg.Do<EntityFieldValue>(v => capturedEfv = v),
            Arg.Any<CancellationToken>()
        );
        var addedChildRows = new List<EntityFieldValueOption>();
        await _entityFieldValueOptions.AddAsync(
            Arg.Do<EntityFieldValueOption>(o => addedChildRows.Add(o)),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(
            Command(
                new()
                {
                    ["shirt_size"] = new List<string> { "Blue", "Red" },
                }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        addedChildRows.Should().HaveCount(2);
        addedChildRows[0].FieldOptionId.Should().Be(blueId);
        addedChildRows[0].SortOrder.Should().Be(0);
        addedChildRows[0].OptionLabelSnapshot.Should().Be("Blue");
        addedChildRows[0].EntityFieldValueId.Should().Be(capturedEfv!.Id);
        addedChildRows[0].TenantId.Should().Be(TenantId); // R1: mirrors the parent exactly
        addedChildRows[1].FieldOptionId.Should().Be(redId);
        addedChildRows[1].SortOrder.Should().Be(1);
        addedChildRows[1].OptionLabelSnapshot.Should().Be("Red");
    }

    [Fact]
    public async Task Handle_ShouldWriteByteIdenticalValueText_OnBothCustomFieldValueAndEntityFieldValue_ForMultiSelect()
    {
        // R5: one serialiser, called from both dual-write targets -- scalarsMatch is
        // raw ==, so this must be byte-identical, not merely "similar".
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        SetUpDefinition(
            definitionId,
            CustomFieldValueType.MultiSelect,
            options: "Red\nGreen\nBlue"
        );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.MultiSelect,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());

        CustomFieldValue? capturedOldRow = null;
        await _values.AddAsync(
            Arg.Do<CustomFieldValue>(v => capturedOldRow = v),
            Arg.Any<CancellationToken>()
        );
        EntityFieldValue? capturedNewRow = null;
        await _entityFieldValues.AddAsync(
            Arg.Do<EntityFieldValue>(v => capturedNewRow = v),
            Arg.Any<CancellationToken>()
        );

        await _handler.Handle(
            Command(
                new()
                {
                    ["shirt_size"] = new List<string> { "Red", "Blue" },
                }
            ),
            CancellationToken.None
        );

        capturedOldRow.Should().NotBeNull();
        capturedNewRow.Should().NotBeNull();
        capturedOldRow!.ValueText.Should().Be("Red\nBlue");
        capturedNewRow!.ValueText.Should().Be(capturedOldRow.ValueText);
    }

    [Fact]
    public async Task Handle_ShouldDiffReplaceChildOptionRows_OnUpdate_KeepingStillSelected_DeletingDropped_AddingNew()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var existingEfvId = Guid.NewGuid();
        var redId = Guid.NewGuid();
        var greenId = Guid.NewGuid();
        var blueId = Guid.NewGuid();
        SetUpExistingCustomFieldValue(
            definitionId,
            existingEfvId,
            CustomFieldValueType.MultiSelect,
            options: "Red\nGreen\nBlue"
        );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.MultiSelect,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldOption>
                {
                    new()
                    {
                        Id = redId,
                        FieldVersionId = versionId,
                        Key = "opt-1",
                        LabelEn = "Red",
                        SortOrder = 1,
                    },
                    new()
                    {
                        Id = greenId,
                        FieldVersionId = versionId,
                        Key = "opt-2",
                        LabelEn = "Green",
                        SortOrder = 2,
                    },
                    new()
                    {
                        Id = blueId,
                        FieldVersionId = versionId,
                        Key = "opt-3",
                        LabelEn = "Blue",
                        SortOrder = 3,
                    },
                }
            );
        var existingEfv = new EntityFieldValue
        {
            Id = existingEfvId,
            FieldDefinitionId = definitionId,
            FieldVersionId = versionId,
            TenantId = TenantId,
            ValueText = "Red\nGreen",
        };
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue> { existingEfv });
        var keptRow = new EntityFieldValueOption
        {
            Id = Guid.NewGuid(),
            EntityFieldValueId = existingEfvId,
            FieldOptionId = redId,
            SortOrder = 0,
            OptionLabelSnapshot = "Red",
        };
        var droppedRow = new EntityFieldValueOption
        {
            Id = Guid.NewGuid(),
            EntityFieldValueId = existingEfvId,
            FieldOptionId = greenId,
            SortOrder = 1,
            OptionLabelSnapshot = "Green",
        };
        _entityFieldValueOptions
            .GetByEntityFieldValueIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<EntityFieldValueOption> { keptRow, droppedRow });
        var addedChildRows = new List<EntityFieldValueOption>();
        await _entityFieldValueOptions.AddAsync(
            Arg.Do<EntityFieldValueOption>(o => addedChildRows.Add(o)),
            Arg.Any<CancellationToken>()
        );

        // New selection: Blue (new), Red (still selected) -- Green is dropped.
        var result = await _handler.Handle(
            Command(
                new()
                {
                    ["shirt_size"] = new List<string> { "Blue", "Red" },
                }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _entityFieldValueOptions.Received(1).Delete(droppedRow);
        _entityFieldValueOptions.DidNotReceive().Delete(keptRow);
        addedChildRows.Should().ContainSingle(o => o.FieldOptionId == blueId && o.SortOrder == 0);
        // Reused in place (not delete+recreate) -- see ReplaceChildOptionRowsAsync's own
        // doc comment for why: avoids a spurious UNIQUE-constraint DbUpdateException a
        // fresh insert racing its own stale row's delete would otherwise risk.
        keptRow.SortOrder.Should().Be(1);
        keptRow.OptionLabelSnapshot.Should().Be("Red");
    }

    [Fact]
    public async Task Handle_ShouldDeleteAllChildOptionRows_WhenMultiSelectValueIsClearedToAnEmptyArray()
    {
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var existingEfvId = Guid.NewGuid();
        var redId = Guid.NewGuid();
        SetUpExistingCustomFieldValue(
            definitionId,
            existingEfvId,
            CustomFieldValueType.MultiSelect,
            options: "Red\nGreen"
        );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.MultiSelect,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldOption>
                {
                    new()
                    {
                        Id = redId,
                        FieldVersionId = versionId,
                        Key = "opt-1",
                        LabelEn = "Red",
                        SortOrder = 1,
                    },
                }
            );
        var existingEfv = new EntityFieldValue
        {
            Id = existingEfvId,
            FieldDefinitionId = definitionId,
            FieldVersionId = versionId,
            TenantId = TenantId,
            ValueText = "Red",
        };
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue> { existingEfv });
        var existingRow = new EntityFieldValueOption
        {
            Id = Guid.NewGuid(),
            EntityFieldValueId = existingEfvId,
            FieldOptionId = redId,
            SortOrder = 0,
            OptionLabelSnapshot = "Red",
        };
        _entityFieldValueOptions
            .GetByEntityFieldValueIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<EntityFieldValueOption> { existingRow });

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = new List<string>() }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        _entityFieldValueOptions.Received(1).Delete(existingRow);
        existingEfv.ValueText.Should().BeNull();
        await _entityFieldValueOptions
            .DidNotReceive()
            .AddAsync(Arg.Any<EntityFieldValueOption>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldOmitUnmatchedLabelFromChildRows_ButStillWriteValueText_ForMultiSelect()
    {
        // D12 fallback, extended to MultiSelect: the FieldOption set doesn't contain
        // "Discontinued" (deactivated/edited after the last sync) -- the value must
        // not be lost from ValueText even though no child row can be created for it.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var redId = Guid.NewGuid();
        SetUpDefinition(
            definitionId,
            CustomFieldValueType.MultiSelect,
            options: "Red\nDiscontinued"
        );
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.MultiSelect,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        _fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldOption>
                {
                    new()
                    {
                        Id = redId,
                        FieldVersionId = versionId,
                        Key = "opt-1",
                        LabelEn = "Red",
                        SortOrder = 1,
                    },
                }
            );
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());
        EntityFieldValue? capturedEfv = null;
        await _entityFieldValues.AddAsync(
            Arg.Do<EntityFieldValue>(v => capturedEfv = v),
            Arg.Any<CancellationToken>()
        );
        var addedChildRows = new List<EntityFieldValueOption>();
        await _entityFieldValueOptions.AddAsync(
            Arg.Do<EntityFieldValueOption>(o => addedChildRows.Add(o)),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(
            Command(
                new()
                {
                    ["shirt_size"] = new List<string> { "Red", "Discontinued" },
                }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        capturedEfv!.ValueText.Should().Be("Red\nDiscontinued");
        addedChildRows.Should().ContainSingle(o => o.FieldOptionId == redId);
    }

    [Fact]
    public async Task Handle_ShouldRejectMultiSelectValue_ExceedingSelectionCeiling()
    {
        var options = string.Join('\n', Enumerable.Range(1, 25).Select(i => $"Option{i}"));
        SetUpDefinition(Guid.NewGuid(), CustomFieldValueType.MultiSelect, options: options);
        var tooMany = Enumerable
            .Range(1, MultiSelectValueTypeHandler.MaxSelections + 1)
            .Select(i => $"Option{i}")
            .ToList();

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = tooMany }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.MaxLength);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectMultiSelectValue_WithADuplicateSelection()
    {
        SetUpDefinition(
            Guid.NewGuid(),
            CustomFieldValueType.MultiSelect,
            options: "Red\nGreen\nBlue"
        );

        var result = await _handler.Handle(
            Command(
                new()
                {
                    ["shirt_size"] = new List<string> { "Red", "Red" },
                }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Unique);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectMultiSelectValue_ContainingALabelNotInAllowedOptions()
    {
        SetUpDefinition(
            Guid.NewGuid(),
            CustomFieldValueType.MultiSelect,
            options: "Red\nGreen\nBlue"
        );

        var result = await _handler.Handle(
            Command(
                new()
                {
                    ["shirt_size"] = new List<string> { "Red", "Purple" },
                }
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldNeverTouchChildOptionRepository_ForANonMultiSelectField()
    {
        // The unconditional ReplaceChildOptionRowsAsync call in the option-write seam
        // must stay a cheap no-op for every other type -- proven here rather than only
        // asserted in a comment: a Select save never adds or deletes a single child row.
        var definitionId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        SetUpDefinition(definitionId, CustomFieldValueType.Select, options: "Small\nMedium");
        _fieldVersions
            .GetByDefinitionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new List<FieldVersion>
                {
                    new()
                    {
                        Id = versionId,
                        FieldDefinitionId = definitionId,
                        ValueType = CustomFieldValueType.Select,
                        Status = FieldVersionStatus.Published,
                    },
                }
            );
        _entityFieldValues
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<EntityFieldValue>());

        var result = await _handler.Handle(
            ValidCommand(selectValue: "Medium"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _entityFieldValueOptions
            .DidNotReceive()
            .AddAsync(Arg.Any<EntityFieldValueOption>(), Arg.Any<CancellationToken>());
        _entityFieldValueOptions.DidNotReceive().Delete(Arg.Any<EntityFieldValueOption>());
    }

    // -- Tier 1 field-level security, write side (pre-plan ruling R5) -----------
    //
    // The first case below is the ONE the whole slice exists for, and it is the pre-plan's
    // named exit gate. This request body is a full replace, so an omitted key clears the
    // stored value -- and a caller who may not READ a field never receives it, so their
    // client necessarily omits it. Without the skip, simply saving the record destroys a
    // value the caller was never allowed to see: no attacker, no interaction, no warning.
    // Compare Handle_ShouldClearExistingRowInPlace_WhenFieldOmittedAndNotRequired above,
    // which asserts exactly that erasure for an UNRESTRICTED field and must keep passing.

    /// <summary>Configures the caller's restricted-field set for the host resource.</summary>
    private void RestrictFields(params string[] keys) =>
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>> { ["person-profiles"] = keys.ToList() }
        );

    [Fact]
    public async Task Handle_ShouldPreserveARestrictedValue_WhenOmittedBecauseTheCallerCannotSeeIt()
    {
        var existing = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = FieldId,
            ValueText = "S",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: false) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });
        RestrictFields("shirt_size");

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        // NOT null. This is the assertion that fails if the skip is removed.
        existing.ValueText.Should().Be("S");
    }

    [Fact]
    public async Task Handle_ShouldReject_WhenTheBodyExplicitlyWritesARestrictedKey()
    {
        var existing = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = FieldId,
            ValueText = "S",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: false) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });
        RestrictFields("shirt_size");

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "L" }),
            CancellationToken.None
        );

        // Rejected, not silently stripped: a stripped key would report success while one
        // field was quietly discarded, and nothing would surface the divergence.
        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        // Atomic: the rejection happens before any mutation, so the stored value is
        // untouched and nothing is persisted.
        existing.ValueText.Should().Be("S");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectARestrictedKey_EvenWhenItsValueMatchesWhatIsStored()
    {
        var existing = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = FieldId,
            ValueText = "S",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: false) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });
        RestrictFields("shirt_size");

        // A no-op write is still a write the caller is not permitted to make, and
        // permitting it would leak: a caller could binary-search the stored value by
        // observing which submissions are accepted.
        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "S" }),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Theory]
    [InlineData(
        "compliance.data-inventory",
        "compliance_data_inventory",
        "ComplianceDataInventory"
    )]
    [InlineData("compliance.data-inventory", "compliance_data_inventory", "compliance")]
    [InlineData("compliance.dsr", "compliance_dsr", "compliancedsr")]
    public async Task Handle_ComplianceReplacement_ShouldPreserveHiddenSiblingAndDenyExplicitWrite(
        string entity,
        string resource,
        string alias
    )
    {
        _entityTypes
            .Get(entity)
            .Returns(new EntityTypeItem(entity, "Compliance", "Record", "سجل", resource));
        _currentUser.HasPermission($"{resource}.update").Returns(true);
        _currentUser.RestrictedFields.Returns(
            new Dictionary<string, List<string>> { [alias] = ["cf:auditNote"] }
        );
        _existence
            .ExistsAsync(entity, OwnerId, TenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var hidden = new Entity
        {
            Id = Guid.NewGuid(),
            EntityTypeKey = entity,
            Key = "auditNote",
            LabelEn = "Review",
            ValueType = CustomFieldValueType.Text,
            IsActive = true,
        };
        var visible = new Entity
        {
            Id = Guid.NewGuid(),
            EntityTypeKey = entity,
            Key = "visible",
            LabelEn = "Visible",
            ValueType = CustomFieldValueType.Text,
            IsActive = true,
        };
        var protectedRow = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = hidden.Id,
            ValueText = "keep",
        };
        var visibleRow = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = visible.Id,
            ValueText = "before",
        };
        _definitions
            .GetActiveByEntityTypeAsync(entity, Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { hidden, visible });
        _values
            .GetByOwnerAsync(entity, OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { protectedRow, visibleRow });

        var saved = await _handler.Handle(
            new SaveEntityCustomFieldValuesCommand(
                entity,
                "encrypted-owner-id",
                new Dictionary<string, object?> { ["visible"] = "after" }
            ),
            CancellationToken.None
        );
        saved.IsSuccess.Should().BeTrue();
        visibleRow.ValueText.Should().Be("after");
        protectedRow.ValueText.Should().Be("keep");

        var denied = await _handler.Handle(
            new SaveEntityCustomFieldValuesCommand(
                entity,
                "encrypted-owner-id",
                new Dictionary<string, object?> { ["auditNote"] = "override" }
            ),
            CancellationToken.None
        );
        denied.Error.Type.Should().Be(ErrorType.Forbidden);
        protectedRow.ValueText.Should().Be("keep");
        visibleRow.ValueText.Should().Be("after");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStillClearAnUnrestrictedField_WhenADifferentFieldIsRestricted()
    {
        var restrictedId = Guid.NewGuid();
        var openId = Guid.NewGuid();
        var restrictedRow = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = restrictedId,
            ValueText = "secret",
        };
        var openRow = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = openId,
            ValueText = "public",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(
                new List<Entity>
                {
                    new()
                    {
                        Id = restrictedId,
                        EntityTypeKey = "contacts.person",
                        Key = "salary",
                        LabelEn = "Salary",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                    new()
                    {
                        Id = openId,
                        EntityTypeKey = "contacts.person",
                        Key = "nickname",
                        LabelEn = "Nickname",
                        ValueType = CustomFieldValueType.Text,
                        IsActive = true,
                    },
                }
            );
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { restrictedRow, openRow });
        RestrictFields("salary");

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        // The skip is scoped to the restricted key alone. Full-replace semantics still
        // apply to everything else -- a blanket "skip the loop" would silently turn every
        // save into a partial update for every field on the entity type.
        restrictedRow.ValueText.Should().Be("secret");
        openRow.ValueText.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldNotDemandARequiredFieldTheCallerIsNotAllowedToSee()
    {
        var existing = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = FieldId,
            ValueText = "S",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: true) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });
        RestrictFields("shirt_size");

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        // Without the skip preceding the required check, this is a 422 naming a field the
        // user cannot see and cannot supply -- the record becomes permanently unsavable for
        // this caller. Configuring required + restricted at all is forbidden by ruling R6
        // at configuration time; this is the runtime backstop, and it must not be a dead end.
        result.IsSuccess.Should().BeTrue();
        existing.ValueText.Should().Be("S");
    }

    [Fact]
    public async Task Handle_ShouldBehaveNormally_WhenNoFieldIsRestricted()
    {
        var existing = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = FieldId,
            ValueText = "S",
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: false) });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });
        RestrictFields("some_other_field");

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "L" }),
            CancellationToken.None
        );

        // A restriction on an unrelated key must not affect this field at all -- neither
        // blocking the write nor skipping it.
        result.IsSuccess.Should().BeTrue();
        existing.ValueText.Should().Be("L");
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenCallerLacksViewSensitivePermissionAndSubmitsSensitiveField()
    {
        _currentUser.HasPermission("custom-fields.view-sensitive").Returns(false);
        _currentUser.IsSystemProtectedAdmin.Returns(false);

        var sensitiveField = new Entity
        {
            Id = Guid.NewGuid(),
            EntityTypeKey = "contacts.person",
            Key = "ssn",
            LabelEn = "SSN",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.Confidential,
            IsActive = true,
        };
        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { sensitiveField });

        var result = await _handler.Handle(
            Command(new() { ["ssn"] = "123-45-6789" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Handle_ShouldPreserveExistingSensitiveField_WhenCallerLacksViewSensitivePermissionAndSubmitsOtherFields()
    {
        _currentUser.HasPermission("custom-fields.view-sensitive").Returns(false);
        _currentUser.IsSystemProtectedAdmin.Returns(false);

        var sensitiveFieldId = Guid.NewGuid();
        var sensitiveDef = new Entity
        {
            Id = sensitiveFieldId,
            EntityTypeKey = "contacts.person",
            Key = "ssn",
            LabelEn = "SSN",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.Confidential,
            IsActive = true,
        };
        var normalField = TextField(required: false);

        var existingSensitiveValue = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = sensitiveFieldId,
            OwnerEntityId = OwnerId,
            ValueText = "encrypted-secret",
        };
        var existingNormalValue = new ValueEntity
        {
            Id = Guid.NewGuid(),
            CustomFieldId = normalField.Id,
            OwnerEntityId = OwnerId,
            ValueText = "M",
        };

        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { sensitiveDef, normalField });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existingSensitiveValue, existingNormalValue });

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "XL" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        existingNormalValue.ValueText.Should().Be("XL");
        existingSensitiveValue.ValueText.Should().Be("encrypted-secret");
    }

    [Fact]
    public async Task Handle_ShouldAllowSavingSensitiveField_WhenCallerHasViewSensitivePermission()
    {
        _currentUser.HasPermission("custom-fields.view-sensitive").Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(false);

        var sensitiveFieldId = Guid.NewGuid();
        var sensitiveDef = new Entity
        {
            Id = sensitiveFieldId,
            EntityTypeKey = "contacts.person",
            Key = "ssn",
            LabelEn = "SSN",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.Confidential,
            IsActive = true,
        };

        _definitions
            .GetActiveByEntityTypeAsync("contacts.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { sensitiveDef });
        _values
            .GetByOwnerAsync("contacts.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["ssn"] = "987-65-4321" }),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _values
            .Received(1)
            .AddAsync(
                Arg.Is<ValueEntity>(v => v.CustomFieldId == sensitiveFieldId),
                Arg.Any<CancellationToken>()
            );
    }
}
