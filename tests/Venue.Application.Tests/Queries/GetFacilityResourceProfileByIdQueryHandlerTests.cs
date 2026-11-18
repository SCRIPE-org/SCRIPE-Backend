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

using Entity = Venue.Domain.Entities.FacilityResourceProfile;

/// <summary>
/// Unit tests for <see cref="GetFacilityResourceProfileByIdQueryHandler"/>.
/// </summary>
public sealed class GetFacilityResourceProfileByIdQueryHandlerTests
{
    private readonly IFacilityResourceProfileRepository _repository =
        Substitute.For<IFacilityResourceProfileRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly GetFacilityResourceProfileByIdQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetFacilityResourceProfileByIdQueryHandlerTests"/> class.
    /// </summary>
    public GetFacilityResourceProfileByIdQueryHandlerTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
        _handler = new GetFacilityResourceProfileByIdQueryHandler(
            _repository,
            _idEncryption,
            _secureIds,
            _l,
            FacilityOperationalScopeGuardTestDouble.Allow()
        );
    }

    /// <summary>Verifies a mapped response is returned when the facility resource profile exists.</summary>
    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var query = new GetFacilityResourceProfileByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            FacilityId = facilityId,
            Code = "PITCH-1",
            Name = "Pitch 1",
            ResourceKindCode = "Pitch",
        };

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be($"enc-{decryptedGuid}");
        result.Value.FacilityId.Should().Be($"enc-{facilityId}");
        result.Value.Code.Should().Be("PITCH-1");
        result.Value.Name.Should().Be("Pitch 1");
        result.Value.ResourceKindCode.Should().Be("Pitch");
    }

    /// <summary>Verifies InvalidId error is returned when the profile identifier is invalid.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var query = new GetFacilityResourceProfileByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    /// <summary>Verifies NotFound error is returned when the profile does not exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var query = new GetFacilityResourceProfileByIdQuery("encrypted-id");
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

    /// <summary>Verifies mapping and ID encryption are skipped when operational scope denies access.</summary>
    [Fact]
    public async Task Handle_ShouldNotMap_WhenTheCurrentOperatorIsOutsideTheOperationalScope()
    {
        var query = new GetFacilityResourceProfileByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = Guid.NewGuid() };
        var deniedHandler = new GetFacilityResourceProfileByIdQueryHandler(
            _repository,
            _idEncryption,
            _secureIds,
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
        _idEncryption.DidNotReceive().Encrypt(Arg.Any<Guid>());
    }
}
