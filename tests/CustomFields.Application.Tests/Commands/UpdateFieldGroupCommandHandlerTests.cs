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

public sealed class UpdateFieldGroupCommandHandlerTests
{
    private readonly IFieldGroupRepository _repository = Substitute.For<IFieldGroupRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateFieldGroupCommandHandler _handler;

    public UpdateFieldGroupCommandHandlerTests()
    {
        _handler = new UpdateFieldGroupCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _currentUser,
            _l
        );
    }

    [Fact]
    public async Task Handle_ShouldUpdateMetadata_WhenSuccessful()
    {
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new FieldGroup
        {
            Id = decryptedGuid,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            LabelEn = "Old",
        };
        var command = new UpdateFieldGroupCommand("encrypted-id", "New Label", "تسمية جديدة", 3);

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _currentUser.TenantId.Returns(tenantId);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        existingEntity.LabelEn.Should().Be("New Label");
        existingEntity.LabelAr.Should().Be("تسمية جديدة");
        existingEntity.SortOrder.Should().Be(3);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var command = new UpdateFieldGroupCommand("invalid-id", "New Label", null, 0);
        _idEncryption.TryDecrypt(command.Id).Returns((Guid?)null);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var command = new UpdateFieldGroupCommand("encrypted-id", "New Label", null, 0);
        var decryptedGuid = Guid.NewGuid();
        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((FieldGroup?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTenantPrincipalTriesToUpdatePlatformGroup()
    {
        // "Four things to get right" #1: a tenant admin must not be able to edit a
        // platform-owned (TenantId=null) group.
        var tenantId = Guid.NewGuid();
        var decryptedGuid = Guid.NewGuid();
        var platformGroup = new FieldGroup
        {
            Id = decryptedGuid,
            TenantId = null,
            EntityTypeKey = "contacts.person",
            LabelEn = "Platform Group",
        };
        var command = new UpdateFieldGroupCommand("encrypted-id", "Hacked Label", null, 0);

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(platformGroup);
        _currentUser.TenantId.Returns(tenantId);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        platformGroup.LabelEn.Should().Be("Platform Group"); // unchanged
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowSystemPrincipalToUpdatePlatformGroup()
    {
        var decryptedGuid = Guid.NewGuid();
        var platformGroup = new FieldGroup
        {
            Id = decryptedGuid,
            TenantId = null,
            EntityTypeKey = "contacts.person",
            LabelEn = "Platform Group",
        };
        var command = new UpdateFieldGroupCommand("encrypted-id", "Updated Label", null, 0);

        _idEncryption.TryDecrypt(command.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(platformGroup);
        _currentUser.TenantId.Returns((Guid?)null); // system principal
        _currentUser.IsSuperAdmin.Returns(true);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        platformGroup.LabelEn.Should().Be("Updated Label");
    }
}
