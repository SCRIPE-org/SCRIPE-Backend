using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Application.Security;
using NSubstitute;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

/// <summary>
/// Unit tests for <see cref="GetFacilityResourceProfilesQueryHandler"/>.
/// </summary>
public sealed class GetFacilityResourceProfilesQueryHandlerTests
{
    private readonly IFacilityResourceProfileRepository _repository =
        Substitute.For<IFacilityResourceProfileRepository>();
    private readonly SecureIdMapper _secureIds;
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetFacilityResourceProfilesQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetFacilityResourceProfilesQueryHandlerTests"/> class.
    /// </summary>
    public GetFacilityResourceProfilesQueryHandlerTests()
    {
        _ids.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_ids));
        _handler = new GetFacilityResourceProfilesQueryHandler(
            _repository,
            _secureIds,
            _ids,
            _l,
            _scope,
            _currentUser
        );
    }

    /// <summary>Verifies the list DTO exposes operating policy and usage types metadata.</summary>
    [Fact]
    public void ListProjection_ContainsTheTimezoneAndUsageTruthRequiredByOperators()
    {
        typeof(FacilityResourceProfileListResponse)
            .GetProperty(nameof(FacilityResourceProfileListResponse.OperatingPolicy))
            .Should()
            .NotBeNull();
        typeof(FacilityResourceProfileListResponse)
            .GetProperty(nameof(FacilityResourceProfileListResponse.UsageTypes))
            .Should()
            .NotBeNull();
    }

    /// <summary>Verifies a valid encrypted facility filter is decrypted and forwarded to the repository.</summary>
    [Fact]
    public async Task Handle_ShouldDecryptAndApplyFacilityConvenienceFilter()
    {
        var facilityId = Guid.NewGuid();
        IReadOnlyList<FacilityResourceProfile> items = [];
        _ids.TryDecrypt("facility-id").Returns(facilityId);
        _repository
            .GetPagedAsync(
                1,
                20,
                null,
                facilityId,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((items, 0));

        var result = await _handler.Handle(
            new GetFacilityResourceProfilesQuery(1, 20, null, "facility-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _repository
            .Received(1)
            .GetPagedAsync(
                1,
                20,
                null,
                facilityId,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>Verifies invalid encrypted facility identifiers fail before querying the repository.</summary>
    [Fact]
    public async Task Handle_ShouldRejectInvalidEncryptedFacilityId()
    {
        _ids.TryDecrypt("invalid").Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetFacilityResourceProfilesQuery(1, 20, null, "invalid"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _repository
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<Guid?>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }
}
