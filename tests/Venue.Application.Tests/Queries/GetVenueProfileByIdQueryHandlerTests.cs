using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using NSubstitute;
using Venue.Application.Queries;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

using Entity = Venue.Domain.Entities.VenueProfile;

/// <summary>
/// Unit tests for <see cref="GetVenueProfileByIdQueryHandler"/>.
/// </summary>
public sealed class GetVenueProfileByIdQueryHandlerTests
{
    private readonly IVenueProfileRepository _repository =
        Substitute.For<IVenueProfileRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ISiteReader _siteReader = Substitute.For<ISiteReader>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetVenueProfileByIdQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetVenueProfileByIdQueryHandlerTests"/> class.
    /// </summary>
    public GetVenueProfileByIdQueryHandlerTests()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));
        _handler = new GetVenueProfileByIdQueryHandler(
            _repository,
            _idEncryption,
            _secureIds,
            _l,
            FacilityOperationalScopeGuardTestDouble.Allow(),
            _siteReader,
            _currentUser
        );
    }

    /// <summary>Verifies a mapped response is returned when the venue profile exists.</summary>
    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        var query = new GetVenueProfileByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            SiteId = siteId,
            Code = "MAIN",
            Name = "Main Venue",
            IsActive = true,
        };

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository
            .GetByIdAsync(decryptedGuid, Arg.Any<CancellationToken>())
            .Returns(existingEntity);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be($"enc-{decryptedGuid}");
        result.Value.SiteId.Should().Be($"enc-{siteId}");
        result.Value.Code.Should().Be("MAIN");
        result.Value.Name.Should().Be("Main Venue");
        result.Value.IsActive.Should().BeTrue();
    }

    /// <summary>Verifies InvalidId error is returned when the venue profile identifier is invalid.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        var query = new GetVenueProfileByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns(Guid.Empty);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    /// <summary>Verifies NotFound error is returned when the venue profile does not exist.</summary>
    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        var query = new GetVenueProfileByIdQuery("encrypted-id");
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
