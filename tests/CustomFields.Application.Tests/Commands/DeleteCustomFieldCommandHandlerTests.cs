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

public sealed class DeleteCustomFieldCommandHandlerTests
{
    private readonly ICustomFieldRepository _repository = Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _fieldDefinitions = Substitute.For<IFieldDefinitionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly DeleteCustomFieldCommandHandler _handler;

    public DeleteCustomFieldCommandHandlerTests()
    {
        _handler = new DeleteCustomFieldCommandHandler(
            _repository, _fieldDefinitions, _idEncryption, _unitOfWork, _currentUser, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenEntityIsDeletedSuccessfully()
    {
        var tenantId = Guid.NewGuid();
        var command = new DeleteCustomFieldCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = tenantId };

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _currentUser.TenantId.Returns(tenantId);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(existingEntity);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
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
        var command = new DeleteCustomFieldCommand("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns((Entity?)null);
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

        var result = await _handler.Handle(new DeleteCustomFieldCommand(_idEncryption.Encrypt(customField.Id)), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(customField);
        _fieldDefinitions.Received(1).Delete(twin);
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
        _fieldDefinitions.GetByIdAsync(customField.Id, Arg.Any<CancellationToken>()).Returns((FieldDefinition?)null);
        _currentUser.TenantId.Returns(_tenantId);

        var result = await _handler.Handle(new DeleteCustomFieldCommand(_idEncryption.Encrypt(customField.Id)), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(customField);
        _fieldDefinitions.DidNotReceiveWithAnyArgs().Delete(default!);
    }
}
