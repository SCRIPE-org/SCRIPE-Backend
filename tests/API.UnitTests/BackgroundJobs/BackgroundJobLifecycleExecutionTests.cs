using System.Reflection;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.BackgroundJobs;
using Xunit;

namespace API.UnitTests.BackgroundJobs;

/// <summary>
/// Proves background job execution lifecycle and server-role discovery.
/// Satisfies Gate closure requirements:
/// 1. Server-role discovery and scheduling for "Venue" and "ResourceSchedulingBooking".
/// 2. Complete transition lifecycle: Hold created -> hold expires -> reservation status changes -> capacity released.
/// 3. Quota reconciliation sweep execution.
/// </summary>
public sealed class BackgroundJobLifecycleExecutionTests
{
    private readonly IBookingHoldRepository _holdRepository =
        Substitute.For<IBookingHoldRepository>();
    private readonly IResourceCapacityBucketRepository _bucketRepository =
        Substitute.For<IResourceCapacityBucketRepository>();
    private readonly ICapacityLedgerEntryRepository _ledgerRepository =
        Substitute.For<ICapacityLedgerEntryRepository>();
    private readonly IBookingStatusHistoryRepository _historyRepository =
        Substitute.For<IBookingStatusHistoryRepository>();
    private readonly IReservationRepository _reservationRepository =
        Substitute.For<IReservationRepository>();
    private readonly IQuotaCounterService _quotaCounterService =
        Substitute.For<IQuotaCounterService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILogger<BookingHoldExpiryJob> _expiryLogger = Substitute.For<
        ILogger<BookingHoldExpiryJob>
    >();
    private readonly ILogger<BookingQuotaReconciliationJob> _reconLogger = Substitute.For<
        ILogger<BookingQuotaReconciliationJob>
    >();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _reservationId = Guid.NewGuid();
    private readonly Guid _holdId = Guid.NewGuid();

    [Fact]
    public void ServerRoleDiscovery_BothBackgroundJobs_DeclareOwnershipForVenueAndResourceSchedulingBooking()
    {
        // Act
        var expiryAttr = typeof(BookingHoldExpiryJob).GetCustomAttribute<JobOwnershipAttribute>();
        var reconAttr =
            typeof(BookingQuotaReconciliationJob).GetCustomAttribute<JobOwnershipAttribute>();

        // Assert
        expiryAttr.Should().NotBeNull();
        expiryAttr!.AllowedModules.Should().Contain("Venue");
        expiryAttr.AllowedModules.Should().Contain("ResourceSchedulingBooking");

        reconAttr.Should().NotBeNull();
        reconAttr!.AllowedModules.Should().Contain("Venue");
        reconAttr.AllowedModules.Should().Contain("ResourceSchedulingBooking");
    }

    [Fact]
    public async Task ExecutionDemonstration_HoldCreated_HoldExpires_ReservationChanges_CapacityAndQuotaReleased()
    {
        // Arrange
        var bucketStart = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);
        var hold = new BookingHold
        {
            Id = _holdId,
            TenantId = _tenantId,
            ReservationId = _reservationId,
            IdempotencyKey = "client-idem-key-100",
            Status = BookingHoldStatus.Active,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-5), // Expired 5 minutes ago
        };

        var holdCreationLedger = new CapacityLedgerEntry
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ResourceId = _resourceId,
            ReservationId = _reservationId,
            BookingHoldId = _holdId,
            BucketStartUtc = bucketStart,
            DeltaQuantity = 1,
            Reason = CapacityLedgerEntryReason.HoldCreated,
        };

        var bucket = new ResourceCapacityBucket
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ResourceId = _resourceId,
            BucketStartUtc = bucketStart,
            ConsumedQuantity = 1,
            Version = 2,
            UpdatedAtUtc = DateTime.UtcNow,
        };

        _holdRepository
            .GetDistinctTenantIdsWithExpiredActiveHoldsAsync(
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<Guid> { _tenantId });
        _holdRepository
            .GetExpiredActiveHoldsForTenantAsync(
                _tenantId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<BookingHold> { hold });
        _holdRepository.TryExpireAsync(_tenantId, _holdId, Arg.Any<CancellationToken>()).Returns(1);
        _ledgerRepository
            .GetByBookingHoldIdIgnoreFiltersAsync(_tenantId, _holdId, Arg.Any<CancellationToken>())
            .Returns(new[] { holdCreationLedger });

        _bucketRepository
            .GetExistingIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                bucketStart,
                Arg.Any<CancellationToken>()
            )
            .Returns(bucket);
        _bucketRepository
            .TryApplyDeltaIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                bucketStart,
                0,
                2,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        _reservationRepository
            .TryExpireHeldReservationAsync(_tenantId, _reservationId, Arg.Any<CancellationToken>())
            .Returns(1);

        CapacityLedgerEntry? capturedReleaseEntry = null;
        await _ledgerRepository.AddAsync(
            Arg.Do<CapacityLedgerEntry>(e => capturedReleaseEntry = e),
            Arg.Any<CancellationToken>()
        );

        BookingStatusHistory? capturedHistoryEntry = null;
        await _historyRepository.AddAsync(
            Arg.Do<BookingStatusHistory>(h => capturedHistoryEntry = h),
            Arg.Any<CancellationToken>()
        );

        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<
                    Func<CancellationToken, Task<Result<BookingHoldExpiryJob.ExpiryOutcome>>>
                >(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async callInfo =>
            {
                var op = callInfo.Arg<
                    Func<CancellationToken, Task<Result<BookingHoldExpiryJob.ExpiryOutcome>>>
                >();
                var ct = callInfo.Arg<CancellationToken>();
                var result = await op(ct);
                if (result.IsSuccess)
                {
                    await _unitOfWork.CommitTransactionAsync(ct);
                }
                else
                {
                    await _unitOfWork.RollbackTransactionAsync(ct);
                }
                return result;
            });

        var job = new BookingHoldExpiryJob(
            _holdRepository,
            _bucketRepository,
            _ledgerRepository,
            _historyRepository,
            _reservationRepository,
            _quotaCounterService,
            _unitOfWork,
            _expiryLogger
        );

        // Act: Execute background sweep
        await job.ExecuteAsync(CancellationToken.None);

        // Assert Step 1: Hold is expired via atomic CAS
        await _holdRepository
            .Received(1)
            .TryExpireAsync(_tenantId, _holdId, Arg.Any<CancellationToken>());

        // Assert Step 2: Capacity bucket is decremented
        await _bucketRepository
            .Received(1)
            .TryApplyDeltaIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                bucketStart,
                0,
                2,
                Arg.Any<CancellationToken>()
            );

        // Assert Step 3: Capacity ledger entry is recorded with negative delta
        capturedReleaseEntry.Should().NotBeNull();
        capturedReleaseEntry!.DeltaQuantity.Should().Be(-1);
        capturedReleaseEntry.Reason.Should().Be(CapacityLedgerEntryReason.HoldExpired);
        capturedReleaseEntry.BookingHoldId.Should().Be(_holdId);
        capturedReleaseEntry.ReservationId.Should().Be(_reservationId);

        // Assert Step 4: Reservation status transitioned to Expired under code T08
        capturedHistoryEntry.Should().NotBeNull();
        capturedHistoryEntry!.FromStatus.Should().Be(ReservationStatus.Held);
        capturedHistoryEntry.ToStatus.Should().Be(ReservationStatus.Expired);
        capturedHistoryEntry.TransitionCode.Should().Be("T08");
        await _reservationRepository
            .Received(1)
            .TryExpireHeldReservationAsync(_tenantId, _reservationId, Arg.Any<CancellationToken>());

        // Assert Step 5: Quota counter slot released and unit of work committed
        await _quotaCounterService
            .Received(1)
            .ReleaseReservationAsync(
                _tenantId,
                QuotaResourceTypes.Reservation,
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecutionDemonstration_QuotaReconciliation_HealsCountersAccurately()
    {
        // Arrange
        var now = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
        _clock.UtcNow.Returns(now);

        _historyRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _tenantId });
        _holdRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _tenantId });

        // 12 confirmed reservations in June (T06), 3 active holds
        _historyRepository
            .CountTransitionsForTenantAsync(
                _tenantId,
                "T06",
                new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc),
                Arg.Any<CancellationToken>()
            )
            .Returns(12);
        _holdRepository
            .CountActiveForTenantAsync(_tenantId, Arg.Any<CancellationToken>())
            .Returns(3);

        var reconciliationJob = new BookingQuotaReconciliationJob(
            _historyRepository,
            _holdRepository,
            _quotaCounterService,
            _clock,
            _reconLogger
        );

        // Act
        await reconciliationJob.ExecuteAsync(CancellationToken.None);

        // Assert: Reconciles with exact confirmed count (12) and active hold count (3)
        await _quotaCounterService
            .Received(1)
            .ReconcileAsync(
                _tenantId,
                QuotaResourceTypes.Reservation,
                12,
                3,
                new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc),
                Arg.Any<CancellationToken>()
            );
    }
}
