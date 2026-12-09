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

using Entity = OrganizationCore.Domain.Entities.Branch;

public sealed class GetBranchByIdQueryHandlerTests
{
    private readonly IBranchRepository _repository = Substitute.For<IBranchRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly TestSecureIdCodec _codec = new();
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly GetBranchByIdQueryHandler _handler;
    private readonly Guid _ownTenantId = Guid.NewGuid();

    public GetBranchByIdQueryHandlerTests()
    {
        _currentUser.TenantId.Returns(_ownTenantId);
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _ids = new SecureIdMapper(_codec);
        _handler = new GetBranchByIdQueryHandler(
            _repository,
            _idEncryption,
            _ids,
            _l,
            _currentUser,
            _scopeResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var query = new GetBranchByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var businessUnitId = Guid.NewGuid();
        var createdAt = DateTime.UtcNow;
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = _ownTenantId,
            Name = "Test Branch",
            BusinessUnitId = businessUnitId,
            TimeZone = "America/New_York",
            CreatedAt = createdAt,
        };
        var expectedResponse = new BranchResponse(
            _ids.Encrypt(decryptedGuid),
            "Test Branch",
            _ids.Encrypt(businessUnitId),
            "America/New_York",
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
        var query = new GetBranchByIdQuery("invalid-id");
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
        var query = new GetBranchByIdQuery("encrypted-id");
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
