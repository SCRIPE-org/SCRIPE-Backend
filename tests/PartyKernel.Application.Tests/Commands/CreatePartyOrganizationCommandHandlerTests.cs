using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using PartyKernel.Application.Commands;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Commands;

using Entity = PartyKernel.Domain.Entities.PartyOrganization;

public sealed class CreatePartyOrganizationCommandHandlerTests
{
    private readonly IPartyOrganizationRepository _repository = Substitute.For<IPartyOrganizationRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreatePartyOrganizationCommandHandler _handler;

    public CreatePartyOrganizationCommandHandlerTests()
    {
        _handler = new CreatePartyOrganizationCommandHandler(_repository, _idEncryption, _unitOfWork, _l, _currentUser);
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        var command = new CreatePartyOrganizationCommand(Guid.NewGuid(), "Sahara Sports Complex LLC", "EG-4471928");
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
        var command = new CreatePartyOrganizationCommand(Guid.NewGuid(), "Nile Valley Athletics Group", null);
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }
}
