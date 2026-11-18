using AstraFlow.Mapper;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using NSubstitute;
using Venue.Application.Queries;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

using Entity = Venue.Domain.Entities.Facility;

/// <summary>
/// Unit tests for <see cref="GetFacilityByIdQueryHandler"/>.
/// </summary>
public sealed class GetFacilityByIdQueryHandlerTests
{
    private readonly IFacilityRepository _repository = Substitute.For<IFacilityRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetFacilityByIdQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetFacilityByIdQueryHandlerTests"/> class.
    /// </summary>
    public GetFacilityByIdQueryHandlerTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
        _handler = new GetFacilityByIdQueryHandler(
            _repository,
            _idEncryption,
            _secureIds,
            _l,
            FacilityOperationalScopeGuardTestDouble.Allow()
        );
    }

    /// <summary>Verifies a mapped response is returned when the facility exists.</summary>
    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var query = new GetFacilityByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var venueProfileId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            VenueProfileId = venueProfileId,
            Code = "BLD-A",
            Name = "Building A",
        };

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be($"enc-{decryptedGuid}");
        result.Value.VenueProfileId.Should().Be($"enc-{venueProfileId}");
        result.Value.Code.Should().Be("BLD-A");
        result.Value.Name.Should().Be("Building A");
    }

    /// <summary>Verifies InvalidId error is returned when the facility identifier is invalid.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var query = new GetFacilityByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    /// <summary>Verifies NotFound error is returned when the facility does not exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var query = new GetFacilityByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
