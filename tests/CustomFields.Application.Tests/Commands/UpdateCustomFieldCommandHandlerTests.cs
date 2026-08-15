using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using CustomFields.Application.Commands;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Application.Abstractions;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

public sealed class UpdateCustomFieldCommandHandlerTests
{
    private readonly ICustomFieldRepository _repository = Substitute.For<ICustomFieldRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly UpdateCustomFieldCommandHandler _handler;

    public UpdateCustomFieldCommandHandlerTests()
    {
        _handler = new UpdateCustomFieldCommandHandler(
            _repository, _idEncryption, _unitOfWork, _currentUser, _l);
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
}
