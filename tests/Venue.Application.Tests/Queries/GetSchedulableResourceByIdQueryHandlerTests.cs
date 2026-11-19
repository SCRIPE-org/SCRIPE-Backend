using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using NSubstitute;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

using Entity = Venue.Domain.Entities.SchedulableResource;

/// <summary>
/// Unit tests for <see cref="GetSchedulableResourceByIdQueryHandler"/>.
/// </summary>
public sealed class GetSchedulableResourceByIdQueryHandlerTests
{
    private readonly ISchedulableResourceRepository _repository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetSchedulableResourceByIdQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetSchedulableResourceByIdQueryHandlerTests"/> class.
    /// </summary>
    public GetSchedulableResourceByIdQueryHandlerTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
        _handler = new GetSchedulableResourceByIdQueryHandler(
            _repository,
            _idEncryption,
            _secureIds,
            _l,
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    /// <summary>Verifies a mapped response is returned when the schedulable resource exists.</summary>
    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var query = new GetSchedulableResourceByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            FacilityResourceProfileId = profileId,
            Name = "Court 1",
            NamedUnitLabel = "Court",
            UnitCount = 1,
            PublicationStatus = PublicationStatus.Draft,
        };

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be($"enc-{decryptedGuid}");
        result.Value.FacilityResourceProfileId.Should().Be($"enc-{profileId}");
        result.Value.Name.Should().Be("Court 1");
        result.Value.NamedUnitLabel.Should().Be("Court");
        result.Value.UnitCount.Should().Be(1);
        result.Value.PublicationStatus.Should().Be(PublicationStatus.Draft);
    }

    /// <summary>Verifies InvalidId error is returned when the resource identifier is invalid.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var query = new GetSchedulableResourceByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    /// <summary>Verifies NotFound error is returned when the resource does not exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var query = new GetSchedulableResourceByIdQuery("encrypted-id");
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
