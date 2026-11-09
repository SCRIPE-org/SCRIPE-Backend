using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Authorization;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Queries;

public sealed class ResourceBlockQueryHandlersTests
{
    private readonly IBlackoutRepository _blackouts = Substitute.For<IBlackoutRepository>();
    private readonly IMaintenanceBlockRepository _maintenance =
        Substitute.For<IMaintenanceBlockRepository>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly Guid _resourceId = Guid.NewGuid();

    private ResourceBlockQueryHandlers Create(VenueOperationalScopeGuard? scope = null)
    {
        _resources
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    TenantId = Guid.NewGuid(),
                    Name = "Court",
                }
            );
        _l[Arg.Any<string>()].Returns("localized");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");
        _ids.Encrypt(Arg.Any<Guid>()).Returns(call => $"enc-{call.Arg<Guid>():N}");
        return new ResourceBlockQueryHandlers(
            _blackouts,
            _maintenance,
            _resources,
            _ids,
            _l,
            scope ?? VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    [Fact]
    public async Task GetBlackouts_ReturnsAuthoringFieldsNeededByTheResourceScopedOperatorList()
    {
        var block = new Blackout
        {
            Id = Guid.NewGuid(),
            ResourceId = _resourceId,
            TenantId = Guid.NewGuid(),
            StartUtc = new DateTime(2026, 9, 15, 9, 0, 0, DateTimeKind.Utc),
            EndUtc = new DateTime(2026, 9, 15, 10, 0, 0, DateTimeKind.Utc),
            TimeZoneId = "Africa/Cairo",
            Reason = "Safety inspection",
            HardBlock = true,
            Version = 4,
        };
        _ids.TryDecrypt("resource-id").Returns(_resourceId);
        _blackouts
            .GetPagedAsync(1, 20, _resourceId, Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<Blackout>)[block], 1));
        var handler = Create();

        var result = await handler.Handle(
            new GetBlackoutsQuery("resource-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.TimeZoneId.Should().Be("Africa/Cairo");
        item.Reason.Should().Be("Safety inspection");
        item.Version.Should().Be(4);
        item.HardBlock.Should().BeTrue();
    }

    [Fact]
    public async Task GetBlackoutById_ReturnsNotFound_WhenTheExistingResourceIsOutsideOperationalScope()
    {
        var blockId = Guid.NewGuid();
        _ids.TryDecrypt("block-id").Returns(blockId);
        _blackouts
            .GetSnapshotAsync(blockId, Arg.Any<CancellationToken>())
            .Returns(
                new Blackout
                {
                    Id = blockId,
                    ResourceId = _resourceId,
                    TenantId = Guid.NewGuid(),
                    StartUtc = DateTime.UtcNow,
                    EndUtc = DateTime.UtcNow.AddHours(1),
                    TimeZoneId = "UTC",
                    Reason = "Private",
                }
            );
        var handler = Create(VenueOperationalScopeGuardTestDouble.Deny());

        var result = await handler.Handle(
            new GetBlackoutByIdQuery("block-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public void BlockDetailQueries_AreNotCacheable_SoScopeRevocationsTakeEffectOnTheNextRead()
    {
        new GetBlackoutByIdQuery("block-id").Should().NotBeAssignableTo<ICacheable>();
        new GetMaintenanceBlockByIdQuery("block-id").Should().NotBeAssignableTo<ICacheable>();
    }
}
