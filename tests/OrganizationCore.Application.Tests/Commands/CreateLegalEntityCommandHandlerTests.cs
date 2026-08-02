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

using Entity = OrganizationCore.Domain.Entities.LegalEntity;

public sealed class CreateLegalEntityCommandHandlerTests
{
    private readonly ILegalEntityRepository _repository = Substitute.For<ILegalEntityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IOrganizationCoreUnitOfWork _unitOfWork = Substitute.For<IOrganizationCoreUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreateLegalEntityCommandHandler _handler;

    public CreateLegalEntityCommandHandlerTests()
    {
        _handler = new CreateLegalEntityCommandHandler(_repository, _idEncryption, _unitOfWork, _l, _currentUser);
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var command = new CreateLegalEntityCommand("Test Legal Entity", "REG-123", "US", "America/New_York");
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");

        await _repository.Received(1).AddAsync(
            Arg.Is<Entity>(e =>
                e.Name == command.Name &&
                e.RegistrationNumber == command.RegistrationNumber &&
                e.Country == command.Country &&
                e.DefaultTimeZone == command.DefaultTimeZone &&
                e.TenantId == tenantId),
            Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
