using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Media.Application.DTOs;
using Media.Application.Mapping;
using Media.Application.Queries;
using Media.Domain.Entities;
using Media.Domain.Interfaces;
using NSubstitute;

namespace Media.Application.Tests.Queries;

using Entity = Media.Domain.Entities.Medias;

public sealed class GetMediasByIdQueryHandlerTests
{
    private readonly IMediasRepository _repository = Substitute.For<IMediasRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _ids = new(new TestSecureIdCodec());
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly GetMediasByIdQueryHandler _handler;

    public GetMediasByIdQueryHandlerTests()
    {
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);
        _handler = new GetMediasByIdQueryHandler(
            _repository,
            _idEncryption,
            _ids,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var query = new GetMediasByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _tenantId };
        var expectedResponse = existingEntity.ToResponse(_ids);

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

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
        var query = new GetMediasByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns((Guid?)null);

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
        var query = new GetMediasByIdQuery("encrypted-id");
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

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityBelongsToAnotherTenant()
    {
        var query = new GetMediasByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var foreignEntity = new Entity { Id = decryptedGuid, TenantId = Guid.NewGuid() };

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(foreignEntity);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
