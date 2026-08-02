using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using PartyKernel.Application.Commands;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.PartyRelationship;

public sealed class CreatePartyRelationshipCommandHandlerTests
{
    private readonly IPartyRelationshipRepository _repository = Substitute.For<IPartyRelationshipRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreatePartyRelationshipCommandHandler _handler;

    public CreatePartyRelationshipCommandHandlerTests()
    {
        _handler = new CreatePartyRelationshipCommandHandler(_repository, _idEncryption, _unitOfWork, _l, _currentUser);
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        var command = new CreatePartyRelationshipCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant_OnCreatedEntity()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        var command = new CreatePartyRelationshipCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.EmergencyContact,
            DateTime.UtcNow,
            DateTime.UtcNow.AddYears(1));
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }
}
