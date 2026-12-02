using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Venue.Application.Queries;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

public sealed class VenueAttentionQueryHandlerTests
{
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IFacilityResourceProfileReader _profiles =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IOperationalScopeAccessResolver _scope =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IVenueAttentionRepository _attention =
        Substitute.For<IVenueAttentionRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();

    [Fact]
    public void Query_RequiresVenueFeature() =>
        new GetVenueAttentionSignalsQuery().RequiredFeatureName.Should().Be("Venue.Enabled");

    [Fact]
    public async Task Handle_ResolvesScopeBeforeCountingAndMapsOpaqueSourceIds()
    {
        var tenantId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var blockId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        _resources
            .GetFacilityResourceProfileIdsAsync(Arg.Any<CancellationToken>())
            .Returns([profileId]);
        _profiles
            .GetOperationalScopeTargetsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new FacilityResourceProfileScopeTarget(profileId, Guid.NewGuid(), Guid.NewGuid()),
            ]);
        _scope
            .GetAccessibleResourceIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([profileId]);
        _attention
            .GetPagedAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == profileId),
                Arg.Any<IReadOnlyCollection<VenueAttentionSignalKind>>(),
                Arg.Any<DateTime>(),
                1,
                20,
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new VenueAttentionSignalPage(
                    [
                        new VenueAttentionSignalProjection(
                            VenueAttentionSignalKind.HardBlackoutOverlapsLiveAllocation,
                            VenueAttentionSeverity.High,
                            resourceId,
                            "Court 1",
                            reservationId,
                            blockId,
                            DateTime.UtcNow,
                            DateTime.UtcNow.AddHours(1),
                            DateTime.UtcNow
                        ),
                    ],
                    1
                )
            );
        _ids.Encrypt(resourceId).Returns("resource-1");
        _ids.Encrypt(reservationId).Returns("reservation-1");
        _ids.Encrypt(blockId).Returns("block-1");

        var result = await Create()
            .Handle(new GetVenueAttentionSignalsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(1);
        result
            .Value.Items.Should()
            .ContainSingle(signal =>
                signal.ResourceId == "resource-1"
                && signal.ReservationId == "reservation-1"
                && signal.BlockId == "block-1"
            );
        await _attention
            .Received(1)
            .GetPagedAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<IReadOnlyCollection<VenueAttentionSignalKind>>(),
                Arg.Any<DateTime>(),
                1,
                20,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_WithholdsEverythingWhenNoSourcePermissionIsGranted()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        _currentUser.HasPermission(Arg.Any<string>()).Returns(false);

        var result = await Create()
            .Handle(new GetVenueAttentionSignalsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().BeEmpty();
        await _resources.DidNotReceiveWithAnyArgs().GetFacilityResourceProfileIdsAsync(default);
        await _attention
            .DidNotReceiveWithAnyArgs()
            .GetPagedAsync(default!, default!, default, default, default, default);
    }

    private VenueAttentionQueryHandler Create() =>
        new(
            _resources,
            _profiles,
            _scope,
            _attention,
            _currentUser,
            _ids,
            NullLogger<VenueAttentionQueryHandler>.Instance
        );
}
