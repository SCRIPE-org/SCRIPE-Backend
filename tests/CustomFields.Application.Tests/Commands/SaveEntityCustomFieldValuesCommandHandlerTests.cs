using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;
using ValueEntity = CustomFields.Domain.Entities.CustomFieldValue;

public sealed class SaveEntityCustomFieldValuesCommandHandlerTests
{
    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values = Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _existence = Substitute.For<IEntityExistenceRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly SaveEntityCustomFieldValuesCommandHandler _handler;

    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid FieldId = Guid.NewGuid();

    public SaveEntityCustomFieldValuesCommandHandlerTests()
    {
        _handler = new SaveEntityCustomFieldValuesCommandHandler(
            _definitions, _values, _entityTypes, _existence, _currentUser, _idEncryption, _unitOfWork, _l);

        _entityTypes.Get("party.person").Returns(
            new EntityTypeItem("party.person", "PartyKernel", "Party Person", "الشخص", "party-people"));
        _currentUser.HasPermission("party-people.update").Returns(true);
        _currentUser.TenantId.Returns(TenantId);
        _currentUser.EffectiveTenantId.Returns(TenantId);
        _idEncryption.TryDecrypt("encrypted-owner-id").Returns(OwnerId);
        _existence.ExistsAsync("party.person", OwnerId, TenantId, Arg.Any<CancellationToken>()).Returns(true);
    }

    private static SaveEntityCustomFieldValuesCommand Command(Dictionary<string, object?> values) =>
        new("party.person", "encrypted-owner-id", values);

    private Entity TextField(bool required = false) => new()
    {
        Id = FieldId, EntityTypeKey = "party.person", Key = "shirt_size",
        LabelEn = "Shirt Size", ValueType = CustomFieldValueType.Text, IsRequired = required, IsActive = true,
    };

    private Entity DateField(bool required = false) => new()
    {
        Id = FieldId, EntityTypeKey = "party.person", Key = "birthday",
        LabelEn = "Birthday", ValueType = CustomFieldValueType.Date, IsRequired = required, IsActive = true,
    };

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.Get("bogus.type").Returns((EntityTypeItem?)null);

        var result = await _handler.Handle(
            new SaveEntityCustomFieldValuesCommand("bogus.type", "encrypted-owner-id", new Dictionary<string, object?>()),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenCallerLacksUpdatePermission()
    {
        _currentUser.HasPermission("party-people.update").Returns(false);

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenOwnerRecordDoesNotExistInCallerTenant()
    {
        _existence.ExistsAsync("party.person", OwnerId, TenantId, Arg.Any<CancellationToken>()).Returns(false);

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenBodyContainsAnUnknownKey()
    {
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField() });

        var result = await _handler.Handle(
            Command(new() { ["not_a_real_field"] = "x" }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenRequiredFieldIsOmitted()
    {
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: true) });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task Handle_ShouldCreateNewValueRow_WhenNoneExistsYet()
    {
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField() });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "M" }), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _values.Received(1).AddAsync(
            Arg.Is<ValueEntity>(v =>
                v.CustomFieldId == FieldId && v.OwnerEntityId == OwnerId &&
                v.EntityTypeKey == "party.person" && v.TenantId == TenantId && v.ValueText == "M"),
            Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldUpdateExistingRow_WithoutCreatingANewOne()
    {
        var existing = new ValueEntity { Id = Guid.NewGuid(), CustomFieldId = FieldId, ValueText = "S" };
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField() });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "L" }), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.ValueText.Should().Be("L");
        await _values.DidNotReceive().AddAsync(Arg.Any<ValueEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldClearExistingRowInPlace_WhenFieldOmittedAndNotRequired()
    {
        var existing = new ValueEntity { Id = Guid.NewGuid(), CustomFieldId = FieldId, ValueText = "S" };
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: false) });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { existing });

        var result = await _handler.Handle(Command(new()), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existing.ValueText.Should().BeNull();
        await _values.DidNotReceive().AddAsync(Arg.Any<ValueEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldUpdateTenantScopedRow_WhenBothGlobalAndTenantScopedRowsExistForSameField()
    {
        var globalRow = new ValueEntity
        {
            Id = Guid.NewGuid(), CustomFieldId = FieldId, TenantId = null, ValueText = "GLOBAL-DEFAULT",
        };
        var tenantRow = new ValueEntity
        {
            Id = Guid.NewGuid(), CustomFieldId = FieldId, TenantId = TenantId, ValueText = "S",
        };
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField() });
        // Both a global (TenantId == null) row and a tenant-scoped row exist for the
        // same CustomFieldId. This is legal: the unique index is on (TenantId,
        // EntityTypeKey, OwnerEntityId, CustomFieldId) and a NULL TenantId doesn't
        // collide with a non-null one, and the global tenant filter
        // (TenantId == null || TenantId == CurrentTenantId) makes both rows visible
        // to this tenant-scoped caller. A bare .ToDictionary(v => v.CustomFieldId)
        // would throw ArgumentException the moment both rows are read together.
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity> { globalRow, tenantRow });

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "L" }), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        tenantRow.ValueText.Should().Be("L");
        globalRow.ValueText.Should().Be("GLOBAL-DEFAULT");
        await _values.DidNotReceive().AddAsync(Arg.Any<ValueEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectSelectValue_NotInAllowedOptions()
    {
        var selectField = new Entity
        {
            Id = FieldId, EntityTypeKey = "party.person", Key = "size", LabelEn = "Size",
            ValueType = CustomFieldValueType.Select, Options = "S\nM\nL", IsActive = true,
        };
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { selectField });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["size"] = "XXL" }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectNumberValue_WhenNotParseable()
    {
        var numberField = new Entity
        {
            Id = FieldId, EntityTypeKey = "party.person", Key = "age", LabelEn = "Age",
            ValueType = CustomFieldValueType.Number, IsActive = true,
        };
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { numberField });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["age"] = "not-a-number" }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldStoreBooleanValue_OnTheBooleanColumn()
    {
        var boolField = new Entity
        {
            Id = FieldId, EntityTypeKey = "party.person", Key = "is_captain", LabelEn = "Is Captain",
            ValueType = CustomFieldValueType.Boolean, IsActive = true,
        };
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { boolField });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        await _handler.Handle(Command(new() { ["is_captain"] = true }), CancellationToken.None);

        await _values.Received(1).AddAsync(
            Arg.Is<ValueEntity>(v => v.ValueBoolean == true && v.ValueText == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectValue_WhenJsonBodyValueIsAnArrayOrObject()
    {
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField() });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        using var doc = JsonDocument.Parse("[1,2,3]");

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = doc.RootElement }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStoreDateValue_OnTheDateColumn()
    {
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { DateField() });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["birthday"] = "2025-06-15T00:00:00Z" }), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _values.Received(1).AddAsync(
            Arg.Is<ValueEntity>(v =>
                v.ValueDate == new DateTime(2025, 6, 15, 0, 0, 0, DateTimeKind.Utc) &&
                v.ValueDate!.Value.Kind == DateTimeKind.Utc),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectDateValue_WhenNotParseable()
    {
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { DateField() });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["birthday"] = "not-a-date" }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenRequiredTextFieldIsEmptyString()
    {
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: true) });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "" }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenRequiredTextFieldIsWhitespaceOnly()
    {
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: true) });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "   " }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task Handle_ShouldAcceptEmptyString_WhenFieldIsNotRequired()
    {
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { TextField(required: false) });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["shirt_size"] = "" }), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    private Entity SelectField(bool required = false) => new()
    {
        Id = FieldId, EntityTypeKey = "party.person", Key = "size",
        LabelEn = "Size", ValueType = CustomFieldValueType.Select, IsRequired = required, IsActive = true,
        Options = "Small\nMedium\nLarge",
    };

    [Fact]
    public async Task Handle_ShouldAcceptSelectValue_WithLeadingOrTrailingWhitespace()
    {
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { SelectField() });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["size"] = " Medium " }), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _values.Received(1).AddAsync(
            Arg.Is<ValueEntity>(v => v.ValueText == "Medium"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectSelectValue_WithDifferentCase()
    {
        _definitions.GetActiveByEntityTypeAsync("party.person", Arg.Any<CancellationToken>())
            .Returns(new List<Entity> { SelectField() });
        _values.GetByOwnerAsync("party.person", OwnerId, Arg.Any<CancellationToken>())
            .Returns(new List<ValueEntity>());

        var result = await _handler.Handle(
            Command(new() { ["size"] = "medium" }), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }
}
