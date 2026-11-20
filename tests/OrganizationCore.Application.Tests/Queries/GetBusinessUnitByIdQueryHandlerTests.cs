using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Queries;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Tests.Queries;

using Entity = OrganizationCore.Domain.Entities.BusinessUnit;

public sealed class GetBusinessUnitByIdQueryHandlerTests
{
    private readonly IBusinessUnitRepository _repository =
        Substitute.For<IBusinessUnitRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly TestSecureIdCodec _codec = new();
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetBusinessUnitByIdQueryHandler _handler;

    public GetBusinessUnitByIdQueryHandlerTests()
    {
        _ids = new SecureIdMapper(_codec);
        _handler = new GetBusinessUnitByIdQueryHandler(_repository, _idEncryption, _ids, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var query = new GetBusinessUnitByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var legalEntityId = Guid.NewGuid();
        var createdAt = DateTime.UtcNow;
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            Name = "Test Business Unit",
            LegalEntityId = legalEntityId,
            CreatedAt = createdAt,
        };
        var expectedResponse = new BusinessUnitResponse(
            _ids.Encrypt(decryptedGuid),
            "Test Business Unit",
            _ids.Encrypt(legalEntityId),
            null,
            createdAt,
            null
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var query = new GetBusinessUnitByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns(Guid.Empty);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var query = new GetBusinessUnitByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
