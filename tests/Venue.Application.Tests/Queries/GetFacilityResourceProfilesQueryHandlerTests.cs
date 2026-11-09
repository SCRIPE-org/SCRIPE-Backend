using AstraFlow.Mapper;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

public sealed class GetFacilityResourceProfilesQueryHandlerTests
{
    private readonly IFacilityResourceProfileRepository _repository =
        Substitute.For<IFacilityResourceProfileRepository>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetFacilityResourceProfilesQueryHandler _handler;

    public GetFacilityResourceProfilesQueryHandlerTests()
    {
        _handler = new GetFacilityResourceProfilesQueryHandler(
            _repository,
            _mapper,
            _ids,
            _l,
            _scope,
            _currentUser
        );
    }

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
        _mapper.Map<List<FacilityResourceProfileListResponse>>(items).Returns([]);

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
