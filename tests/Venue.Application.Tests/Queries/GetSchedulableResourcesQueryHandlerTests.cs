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

/// <summary>
/// Unit tests for <see cref="GetSchedulableResourcesQueryHandler"/>.
/// </summary>
public sealed class GetSchedulableResourcesQueryHandlerTests
{
    private readonly ISchedulableResourceRepository _repository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetSchedulableResourcesQueryHandler _handler;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetSchedulableResourcesQueryHandlerTests"/> class.
    /// </summary>
    public GetSchedulableResourcesQueryHandlerTests()
    {
        _ids.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_ids));
        _l[Arg.Any<string>()].Returns("localized message");
        _handler = new GetSchedulableResourcesQueryHandler(
            _repository,
            _ids,
            _secureIds,
            _l,
            _scope,
            _currentUser
        );
    }

    /// <summary>Verifies encrypted facility profile filters are decrypted and forwarded to the repository.</summary>
    [Fact]
    public async Task Handle_ForwardsDecryptedFacilityProfileFilter_ToTenantScopedRepository()
    {
        var firstProfileId = Guid.NewGuid();
        var secondProfileId = Guid.NewGuid();
        var items = new List<SchedulableResource>();
        _ids.TryDecrypt("profile-one").Returns(firstProfileId);
        _ids.TryDecrypt("profile-two").Returns(secondProfileId);
        _repository
            .GetPagedAsync(
                1,
                100,
                null,
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids.Count == 2 && ids.Contains(firstProfileId) && ids.Contains(secondProfileId)
                ),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<SchedulableResource>)items, 0));

        var result = await _handler.Handle(
            new GetSchedulableResourcesQuery(1, 100, null, ["profile-one", "profile-two"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _repository
            .Received(1)
            .GetPagedAsync(
                1,
                100,
                null,
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids.Count == 2 && ids.Contains(firstProfileId) && ids.Contains(secondProfileId)
                ),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>Verifies malformed facility profile filters are rejected before querying the repository.</summary>
    [Fact]
    public async Task Handle_RejectsMalformedFacilityProfileFilter_BeforeRepositoryRead()
    {
        _ids.TryDecrypt("not-an-id").Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetSchedulableResourcesQuery(FacilityResourceProfileIds: ["not-an-id"]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>Verifies exceeding the maximum facility profile filter count fails with Range.</summary>
    [Fact]
    public async Task Handle_RejectsMoreThanBoundedFacilityProfileFilters()
    {
        var filter = Enumerable
            .Range(0, GetSchedulableResourcesQueryHandler.MaxFacilityResourceProfileFilters + 1)
            .Select(index => $"profile-{index}")
            .ToArray();

        var result = await _handler.Handle(
            new GetSchedulableResourcesQuery(FacilityResourceProfileIds: filter),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        _ids.DidNotReceiveWithAnyArgs().TryDecrypt(default!);
        await _repository
            .DidNotReceiveWithAnyArgs()
            .GetPagedAsync(default, default, default, default, default);
    }
}
