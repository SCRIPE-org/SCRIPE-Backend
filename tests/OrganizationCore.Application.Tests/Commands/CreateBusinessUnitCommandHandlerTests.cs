using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using OrganizationCore.Application.Commands;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Application.Abstractions;

namespace OrganizationCore.Application.Tests.Commands;

using Entity = OrganizationCore.Domain.Entities.BusinessUnit;

public sealed class CreateBusinessUnitCommandHandlerTests
{
    private readonly IBusinessUnitRepository _repository = Substitute.For<IBusinessUnitRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreateBusinessUnitCommandHandler _handler;

    public CreateBusinessUnitCommandHandlerTests()
    {
        _handler = new CreateBusinessUnitCommandHandler(_repository, _idEncryption, _unitOfWork, _l, _currentUser);
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var legalEntityId = Guid.NewGuid();
        var parentBusinessUnitId = Guid.NewGuid();
        var command = new CreateBusinessUnitCommand("Test Business Unit", legalEntityId, parentBusinessUnitId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");

        await _repository.Received(1).AddAsync(
            Arg.Is<Entity>(e =>
                e.Name == command.Name &&
                e.LegalEntityId == command.LegalEntityId &&
                e.ParentBusinessUnitId == command.ParentBusinessUnitId &&
                e.TenantId == tenantId),
            Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
