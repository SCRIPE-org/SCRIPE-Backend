using AstraFlow.Mapper;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Integrations.Application.DTOs;
using Integrations.Application.Queries;
using Integrations.Domain.Entities;
using Integrations.Domain.Interfaces;
using NSubstitute;

namespace Integrations.Application.Tests.Queries;

using Entity = Integrations.Domain.Entities.Integration;

public sealed class GetIntegrationByIdQueryHandlerTests
{
    private readonly IIntegrationRepository _repository = Substitute.For<IIntegrationRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetIntegrationByIdQueryHandler _handler;

    public GetIntegrationByIdQueryHandlerTests()
    {
        _handler = new GetIntegrationByIdQueryHandler(_repository, _idEncryption, _mapper, _l);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var query = new GetIntegrationByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid };
        var expectedResponse = new IntegrationResponse(
            query.Id,
            "Integration",
            null,
            true,
            DateTime.UtcNow,
            null
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _mapper.Map<IntegrationResponse>(existingEntity).Returns(expectedResponse);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var query = new GetIntegrationByIdQuery("invalid-id");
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
        var query = new GetIntegrationByIdQuery("encrypted-id");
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
