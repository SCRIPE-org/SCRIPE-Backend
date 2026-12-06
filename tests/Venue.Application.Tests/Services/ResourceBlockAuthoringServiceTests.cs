using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Services;

public sealed class ResourceBlockAuthoringServiceTests
{
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IBlackoutRepository _blackouts = Substitute.For<IBlackoutRepository>();
    private readonly IMaintenanceBlockRepository _maintenance =
        Substitute.For<IMaintenanceBlockRepository>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();

    private ResourceBlockAuthoringService Create(VenueOperationalScopeGuard? scope = null)
    {
        _unitOfWork.ConfigureExecuteInTransaction<Result>();
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _ids.TryDecrypt("resource-id").Returns(_resourceId);
        _ids.Encrypt(Arg.Any<Guid>()).Returns("block-id");
        _resources
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    TenantId = _tenantId,
                    Name = "Court",
                }
            );
        _l[Arg.Any<string>()].Returns("localized");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");
        return new ResourceBlockAuthoringService(
            _resources,
            _blackouts,
            _maintenance,
            _unitOfWork,
            _ids,
            _l,
            _currentUser,
            scope ?? VenueOperationalScopeGuardTestDouble.Allow(),
            NullLogger<ResourceBlockAuthoringService>.Instance
        );
    }

    [Fact]
    public async Task CreateBlackout_StoresTenantScopedHalfOpenUtcInterval()
    {
        var service = Create();
        Blackout? captured = null;
        await _blackouts.AddAsync(
            Arg.Do<Blackout>(block => captured = block),
            Arg.Any<CancellationToken>()
        );

        var result = await service.CreateBlackoutAsync(
            "resource-id",
            "UTC",
            new DateTime(2026, 9, 15, 9, 0, 0, DateTimeKind.Unspecified),
            new DateTime(2026, 9, 15, 10, 0, 0, DateTimeKind.Unspecified),
            true,
            "  Safety inspection  ",
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured!.TenantId.Should().Be(_tenantId);
        captured.ResourceId.Should().Be(_resourceId);
        captured.StartUtc.Should().Be(new DateTime(2026, 9, 15, 9, 0, 0, DateTimeKind.Utc));
        captured.EndUtc.Should().Be(new DateTime(2026, 9, 15, 10, 0, 0, DateTimeKind.Utc));
        captured.Reason.Should().Be("Safety inspection");
        captured.Version.Should().Be(1);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateMaintenanceBlock_RejectsEndAtStart_ForHalfOpenIntervals()
    {
        var service = Create();
        var instant = new DateTime(2026, 9, 15, 9, 0, 0, DateTimeKind.Unspecified);

        var result = await service.CreateMaintenanceBlockAsync(
            "resource-id",
            "UTC",
            instant,
            instant,
            false,
            "Routine",
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Range);
        await _maintenance
            .DidNotReceive()
            .AddAsync(Arg.Any<MaintenanceBlock>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateBlackout_StopsBeforePersistence_WhenResourceIsOutsideOperationalScope()
    {
        var service = Create(VenueOperationalScopeGuardTestDouble.Deny());

        var result = await service.CreateBlackoutAsync(
            "resource-id",
            "UTC",
            new DateTime(2026, 9, 15, 9, 0, 0),
            new DateTime(2026, 9, 15, 10, 0, 0),
            true,
            "Safety",
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _blackouts
            .DidNotReceive()
            .AddAsync(Arg.Any<Blackout>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateBlackout_ReturnsConflict_WhenCasLoses()
    {
        var blockId = Guid.NewGuid();
        _ids.TryDecrypt("block-id").Returns(blockId);
        var service = Create();
        _blackouts
            .GetSnapshotAsync(blockId, Arg.Any<CancellationToken>())
            .Returns(
                new Blackout
                {
                    Id = blockId,
                    TenantId = _tenantId,
                    ResourceId = _resourceId,
                    StartUtc = new DateTime(2026, 9, 15, 9, 0, 0, DateTimeKind.Utc),
                    EndUtc = new DateTime(2026, 9, 15, 10, 0, 0, DateTimeKind.Utc),
                    TimeZoneId = "UTC",
                    Reason = "Safety",
                    Version = 3,
                }
            );
        _blackouts.TryAdvanceVersionAsync(blockId, 3, Arg.Any<CancellationToken>()).Returns(0);

        var result = await service.UpdateBlackoutAsync(
            "block-id",
            "UTC",
            new DateTime(2026, 9, 15, 11, 0, 0),
            new DateTime(2026, 9, 15, 12, 0, 0),
            true,
            "Safety",
            3,
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _blackouts
            .DidNotReceive()
            .GetForUpdateAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateBlackout_ReturnsConflict_WhenRowVersionMismatchesSnapshot()
    {
        var blockId = Guid.NewGuid();
        _ids.TryDecrypt("block-id").Returns(blockId);
        var service = Create();
        _blackouts
            .GetSnapshotAsync(blockId, Arg.Any<CancellationToken>())
            .Returns(
                new Blackout
                {
                    Id = blockId,
                    TenantId = _tenantId,
                    ResourceId = _resourceId,
                    StartUtc = new DateTime(2026, 9, 15, 9, 0, 0, DateTimeKind.Utc),
                    EndUtc = new DateTime(2026, 9, 15, 10, 0, 0, DateTimeKind.Utc),
                    TimeZoneId = "UTC",
                    Reason = "Safety",
                    Version = 3,
                    RowVersion = [1, 2, 3, 4],
                }
            );

        var result = await service.UpdateBlackoutAsync(
            "block-id",
            "UTC",
            new DateTime(2026, 9, 15, 11, 0, 0),
            new DateTime(2026, 9, 15, 12, 0, 0),
            true,
            "Safety",
            3,
            [9, 9, 9, 9],
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _blackouts
            .DidNotReceive()
            .TryAdvanceVersionAsync(Arg.Any<Guid>(), Arg.Any<long>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteBlackout_ReturnsValidation_WhenEmptyRowVersionIsSupplied()
    {
        var blockId = Guid.NewGuid();
        _ids.TryDecrypt("block-id").Returns(blockId);
        var service = Create();
        _blackouts
            .GetSnapshotAsync(blockId, Arg.Any<CancellationToken>())
            .Returns(
                new Blackout
                {
                    Id = blockId,
                    TenantId = _tenantId,
                    ResourceId = _resourceId,
                    StartUtc = new DateTime(2026, 9, 15, 9, 0, 0, DateTimeKind.Utc),
                    EndUtc = new DateTime(2026, 9, 15, 10, 0, 0, DateTimeKind.Utc),
                    TimeZoneId = "UTC",
                    Reason = "Safety",
                    Version = 3,
                    RowVersion = [1, 2, 3, 4],
                }
            );

        var result = await service.DeleteBlackoutAsync(
            "block-id",
            3,
            Array.Empty<byte>(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _blackouts
            .DidNotReceive()
            .TryAdvanceVersionAsync(Arg.Any<Guid>(), Arg.Any<long>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateMaintenanceBlock_ReturnsConflict_WhenRowVersionMismatchesSnapshot()
    {
        var blockId = Guid.NewGuid();
        _ids.TryDecrypt("block-id").Returns(blockId);
        var service = Create();
        _maintenance
            .GetSnapshotAsync(blockId, Arg.Any<CancellationToken>())
            .Returns(
                new MaintenanceBlock
                {
                    Id = blockId,
                    TenantId = _tenantId,
                    ResourceId = _resourceId,
                    StartUtc = new DateTime(2026, 9, 15, 9, 0, 0, DateTimeKind.Utc),
                    EndUtc = new DateTime(2026, 9, 15, 10, 0, 0, DateTimeKind.Utc),
                    TimeZoneId = "UTC",
                    Reason = "Routine",
                    Version = 2,
                    RowVersion = [1, 2, 3, 4],
                }
            );

        var result = await service.UpdateMaintenanceBlockAsync(
            "block-id",
            "UTC",
            new DateTime(2026, 9, 15, 11, 0, 0),
            new DateTime(2026, 9, 15, 12, 0, 0),
            false,
            "Routine",
            2,
            [5, 6, 7, 8],
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _maintenance
            .DidNotReceive()
            .TryAdvanceVersionAsync(Arg.Any<Guid>(), Arg.Any<long>(), Arg.Any<CancellationToken>());
    }
}
