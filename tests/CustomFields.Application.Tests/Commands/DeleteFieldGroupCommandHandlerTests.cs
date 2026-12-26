using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

public sealed class DeleteFieldGroupCommandHandlerTests
{
    private readonly IFieldGroupRepository _repository = Substitute.For<IFieldGroupRepository>();
    private readonly IFieldDefinitionRepository _fieldDefinitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly DeleteFieldGroupCommandHandler _handler;

    public DeleteFieldGroupCommandHandlerTests()
    {
        _handler = new DeleteFieldGroupCommandHandler(
            _repository,
            _fieldDefinitions,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _l
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenGroupIsDeletedSuccessfully()
    {
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new FieldGroup
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
        };
        var command = new DeleteFieldGroupCommand("encrypted-id");

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _currentUser.TenantId.Returns(tenantId);
        _fieldDefinitions
            .GetByFieldGroupIdIgnoringTenantAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(new List<FieldDefinition>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _repository.Received(1).Delete(existingEntity);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var command = new DeleteFieldGroupCommand("invalid-id");
        _idEncryption.TryDecrypt(command.Id).Returns((Guid?)null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        _repository.DidNotReceive().Delete(Arg.Any<FieldGroup>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTenantPrincipalTriesToDeletePlatformGroup()
    {
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var platformGroup = new FieldGroup
        {
            Id = decryptedGuid,
            TenantId = null,
            EntityTypeKey = "contacts.person",
        };
        var command = new DeleteFieldGroupCommand("encrypted-id");

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(platformGroup);
        _currentUser.TenantId.Returns(tenantId);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _repository.DidNotReceive().Delete(Arg.Any<FieldGroup>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Delete-behaviour decision ("four things to get right" #2): every FieldDefinition
    // that was in the deleted group is explicitly ungrouped (FieldGroupId = null) in
    // the SAME SaveChangesAsync call -- because FieldGroup is ISoftDeletable, Delete()
    // issues an UPDATE not a real SQL DELETE, so the DB-level
    // OnDelete(DeleteBehavior.SetNull) FK action never fires for it.
    [Fact]
    public async Task Handle_ShouldUngroupEveryMemberFieldDefinition_InTheSameSaveChangesCall()
    {
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var group = new FieldGroup
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
        };
        var member1 = new FieldDefinition
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FieldGroupId = decryptedGuid,
        };
        var member2 = new FieldDefinition
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            FieldGroupId = decryptedGuid,
        };
        var command = new DeleteFieldGroupCommand("encrypted-id");

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(group);
        _currentUser.TenantId.Returns(tenantId);
        _fieldDefinitions
            .GetByFieldGroupIdIgnoringTenantAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(new List<FieldDefinition> { member1, member2 });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        member1.FieldGroupId.Should().BeNull();
        member2.FieldGroupId.Should().BeNull();
        _fieldDefinitions.Received(1).Update(member1);
        _fieldDefinitions.Received(1).Update(member2);
        _repository.Received(1).Delete(group);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenNoMemberFieldDefinitionsExist()
    {
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var group = new FieldGroup
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
        };
        var command = new DeleteFieldGroupCommand("encrypted-id");

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository.GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(group);
        _currentUser.TenantId.Returns(tenantId);
        _fieldDefinitions
            .GetByFieldGroupIdIgnoringTenantAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(new List<FieldDefinition>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _fieldDefinitions.DidNotReceiveWithAnyArgs().Update(default!);
        // Fix round 1 (T-3): pins that the sweep ITSELF ran (queried for members) even
        // though it found none -- without this, deleting the whole sweep call would still
        // pass this test identically, since an empty member list produces no Update calls
        // either way.
        await _fieldDefinitions
            .Received(1)
            .GetByFieldGroupIdIgnoringTenantAsync(decryptedGuid, Arg.Any<CancellationToken>());
    }
}
