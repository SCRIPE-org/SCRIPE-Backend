using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Tests.Commands;

public sealed class CreateFieldGroupCommandHandlerTests
{
    private readonly IFieldGroupRepository _repository = Substitute.For<IFieldGroupRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork = Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly CreateFieldGroupCommandHandler _handler;

    public CreateFieldGroupCommandHandlerTests()
    {
        _handler = new CreateFieldGroupCommandHandler(
            _repository, _idEncryption, _unitOfWork, _entityTypes, _currentUser, _l);
    }

    private static CreateFieldGroupCommand ValidCommand(bool isGlobal = false) =>
        new("party.person", "Contact Details", "تفاصيل الاتصال", 0, isGlobal);

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_AndStampCurrentTenant_WhenCreatedSuccessfully()
    {
        var tenantId = Guid.NewGuid();
        _entityTypes.IsRegistered("party.person").Returns(true);
        _currentUser.TenantId.Returns(tenantId);
        // Fix round 1 (T-4): Encrypt is stubbed for a SPECIFIC guid, not Arg.Any -- an
        // unconfigured NSubstitute call (e.g. the handler encrypting some other/default
        // guid) now returns null instead of the same fixed string every guid would have
        // produced, so result.Value.Should().Be(...) below actually pins which id was
        // encrypted, not merely that encryption happened at all.
        Guid? encryptedGuidArg = null;
        _idEncryption.Encrypt(Arg.Do<Guid>(g => encryptedGuidArg = g)).Returns("encrypted-id");

        FieldGroup? captured = null;
        await _repository.AddAsync(Arg.Do<FieldGroup>(g => captured = g), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
        captured.LabelEn.Should().Be("Contact Details");
        encryptedGuidArg.Should().Be(captured.Id, "the returned id must be the CREATED entity's own id");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.IsRegistered("party.person").Returns(false);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceive().AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenNonSuperAdminRequestsGlobal()
    {
        _entityTypes.IsRegistered("party.person").Returns(true);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await _handler.Handle(ValidCommand(isGlobal: true), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _repository.DidNotReceive().AddAsync(Arg.Any<FieldGroup>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldCreateGlobalGroup_WhenSuperAdminRequestsGlobal()
    {
        var tenantId = Guid.NewGuid();
        _entityTypes.IsRegistered("party.person").Returns(true);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.IsSuperAdmin.Returns(true);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        FieldGroup? captured = null;
        await _repository.AddAsync(Arg.Do<FieldGroup>(g => captured = g), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(ValidCommand(isGlobal: true), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.TenantId.Should().BeNull();
    }
}
