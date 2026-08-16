using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using CustomFields.Application.Commands;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Application.Abstractions;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

public sealed class UpdateCustomFieldCommandHandlerTests
{
    private readonly ICustomFieldRepository _repository = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _fieldDefinitions = Substitute.For<IFieldDefinitionRepository>();
    private readonly IFieldVersionRepository _fieldVersions = Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions = Substitute.For<IFieldOptionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly UpdateCustomFieldCommandHandler _handler;

    public UpdateCustomFieldCommandHandlerTests()
    {
        _handler = new UpdateCustomFieldCommandHandler(
            _repository, _fieldDefinitions, _fieldVersions, _fieldOptions, _idEncryption, _unitOfWork, _currentUser, _l);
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
            EntityTypeKey = "party.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
            ValueType = CustomFieldValueType.Text,
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _currentUser.TenantId.Returns(tenantId);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.LabelEn.Should().Be("Updated Label");
        existingEntity.LabelAr.Should().Be("تسمية محدثة");
        existingEntity.IsRequired.Should().BeTrue();
        existingEntity.SortOrder.Should().Be(5);
        // Key and EntityTypeKey are immutable.
        existingEntity.Key.Should().Be("shirt_size");
        existingEntity.EntityTypeKey.Should().Be("party.person");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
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
        var command = Command();
        var decryptedGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenSelectFieldClearsOptions()
    {
        var command = Command(options: null);
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            EntityTypeKey = "party.person",
            Key = "position",
            LabelEn = "Position",
            ValueType = CustomFieldValueType.Select,
            Options = "gk\ncb",
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTenantPrincipalTriesToUpdateSystemLevelField()
    {
        // P1 ownership guard: a tenant admin must not mutate a TenantId=null system-level
        // field exposed to every tenant by the global query filter.
        var tenantId = Guid.NewGuid();
        var command = Command(options: null);
        var decryptedGuid = Guid.NewGuid();
        var systemField = new Entity
        {
            Id = decryptedGuid,
            TenantId = null,
            EntityTypeKey = "party.person",
            Key = "shirt_size",
            LabelEn = "Global Label",
            ValueType = CustomFieldValueType.Text,
        };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(systemField);
        _currentUser.TenantId.Returns((Guid?)tenantId); // tenant-scoped principal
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
            EntityTypeKey = "party.person",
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
        _fieldVersions.GetByDefinitionIdsAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(twin.Id)), Arg.Any<CancellationToken>())
            .Returns(new List<FieldVersion>()); // no version -- definition-only mirror path
        _currentUser.TenantId.Returns(_tenantId);

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id), "New Label", null, null, null, false, null, 5, false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        twin.LabelEn.Should().Be("New Label");
        twin.SortOrder.Should().Be(5);
        twin.IsActive.Should().BeFalse();
        _fieldDefinitions.Received(1).Update(twin);
    }

    [Fact]
    public async Task Handle_ShouldReplaceFieldOptionSet_WhenSelectOptionsEdited()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "party.person",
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
        var oldOption = new FieldOption
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            FieldVersionId = version.Id,
            Key = "opt-1",
            LabelEn = "Old1",
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(twin);
        _fieldVersions.GetByDefinitionIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldVersion> { version });
        _fieldOptions.GetByVersionIdsAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(version.Id)), Arg.Any<CancellationToken>())
            .Returns(new List<FieldOption> { oldOption });
        _currentUser.TenantId.Returns(_tenantId);

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id), "Label", null, null, null, true, "New1\nNew2\nNew3", 0, true);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _fieldOptions.Received(1).DeleteRange(Arg.Is<IEnumerable<FieldOption>>(opts => opts.Contains(oldOption)));
        await _fieldOptions.Received(1).AddRangeAsync(
            Arg.Is<IEnumerable<FieldOption>>(opts => opts.Count() == 3
                && opts.Select(o => o.LabelEn).SequenceEqual(new[] { "New1", "New2", "New3" })),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenNoTwinExists()
    {
        var customField = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            EntityTypeKey = "party.person",
            Key = "shirt_size",
            LabelEn = "Old Label",
            ValueType = CustomFieldValueType.Text,
        };

        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(customField.Id);
        _repository.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns(customField);
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns((FieldDefinition?)null);
        _currentUser.TenantId.Returns(_tenantId);

        var command = new UpdateCustomFieldCommand(
            _idEncryption.Encrypt(customField.Id), "New Label", null, null, null, false, null, 0, true);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _fieldDefinitions.DidNotReceiveWithAnyArgs().Update(default!);
        _fieldOptions.DidNotReceiveWithAnyArgs().DeleteRange(default!);
    }
}
