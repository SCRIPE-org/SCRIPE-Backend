using AstraFlow.Mapper;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

using Entity = Venue.Domain.Entities.FacilityResourceProfile;

public sealed class GetFacilityResourceProfileByIdQueryHandlerTests
{
    private readonly IFacilityResourceProfileRepository _repository =
        Substitute.For<IFacilityResourceProfileRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetFacilityResourceProfileByIdQueryHandler _handler;

    public GetFacilityResourceProfileByIdQueryHandlerTests()
    {
        _handler = new GetFacilityResourceProfileByIdQueryHandler(
            _repository,
            _idEncryption,
            _mapper,
            _l,
            FacilityOperationalScopeGuardTestDouble.Allow()
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var query = new GetFacilityResourceProfileByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid };
        var expectedResponse = new FacilityResourceProfileResponse(
            query.Id,
            "encrypted-facility-id",
            "PITCH-1",
            "Pitch 1",
            null,
            "Pitch",
            null,
            Array.Empty<UsageTypeInput>(),
            DateTime.UtcNow,
            null
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);
        _mapper.Map<FacilityResourceProfileResponse>(existingEntity).Returns(expectedResponse);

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
        var query = new GetFacilityResourceProfileByIdQuery("invalid-id");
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
        var query = new GetFacilityResourceProfileByIdQuery("encrypted-id");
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
    public async Task Handle_ShouldNotMap_WhenTheCurrentOperatorIsOutsideTheOperationalScope()
    {
        var query = new GetFacilityResourceProfileByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = Guid.NewGuid() };
        var deniedHandler = new GetFacilityResourceProfileByIdQueryHandler(
            _repository,
            _idEncryption,
            _mapper,
            _l,
            FacilityOperationalScopeGuardTestDouble.Deny()
        );

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await deniedHandler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        _mapper.DidNotReceive().Map<FacilityResourceProfileResponse>(Arg.Any<Entity>());
    }
}
