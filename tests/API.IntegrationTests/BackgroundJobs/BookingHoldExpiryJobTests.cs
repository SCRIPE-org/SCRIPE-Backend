using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Venue.Application.Abstractions;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.BackgroundJobs;
using Xunit;

namespace API.IntegrationTests.BackgroundJobs;

/// <summary>
/// BookingHoldExpiryJob (T08) — Decision Register D-24's CAS release protocol, D-22's quota
/// release, and R-04's explicit-IgnoreFilters/explicit-tenant-loop mandate. Repositories are mocked
/// (NSubstitute), matching this codebase's established background-job test style
/// (PendingSignupReaperJobTests) rather than a real database — no Docker/Testcontainers available.
/// </summary>
public sealed class BookingHoldExpiryJobTests
{
    private const string QuotaResourceType = QuotaResourceTypes.Reservation; // VEN-01B shared constant

    private readonly IBookingHoldRepository _bookingHoldRepository =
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
    private readonly ILogger<BookingHoldExpiryJob> _logger = Substitute.For<
        ILogger<BookingHoldExpiryJob>
    >();
    private readonly BookingHoldExpiryJob _sut;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _reservationId = Guid.NewGuid();

    public BookingHoldExpiryJobTests()
    {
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
                try
                {
                    var result = await op(ct);
                    if (result.IsFailure)
                    {
                        await _unitOfWork.RollbackTransactionAsync(ct);
                    }
                    else
                    {
                        await _unitOfWork.CommitTransactionAsync(ct);
                    }
                    return result;
                }
                catch (OperationCanceledException)
                {
                    await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                    throw;
                }
                catch
                {
                    await _unitOfWork.RollbackTransactionAsync(ct);
                    throw;
                }
            });

        _sut = new BookingHoldExpiryJob(
            _bookingHoldRepository,
            _bucketRepository,
            _ledgerRepository,
            _historyRepository,
            _reservationRepository,
            _quotaCounterService,
            _unitOfWork,
            _logger
        );
    }

    private static DateTime Utc(int hour, int minute) =>
        new(2026, 1, 1, hour, minute, 0, DateTimeKind.Utc);

    private BookingHold ExpiredHold() =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ReservationId = _reservationId,
            IdempotencyKey = "client-idem-key-1",
            Status = BookingHoldStatus.Active,
            ExpiresAtUtc = Utc(9, 0),
        };

    private CapacityLedgerEntry HoldCreatedEntry(
        Guid holdId,
        DateTime bucketStartUtc,
        int delta = 1
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ResourceId = _resourceId,
            ReservationId = _reservationId,
            BookingHoldId = holdId,
            BucketStartUtc = bucketStartUtc,
            DeltaQuantity = delta,
            Reason = CapacityLedgerEntryReason.HoldCreated,
        };

    private ResourceCapacityBucket Bucket(DateTime bucketStartUtc, int consumed, int version) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ResourceId = _resourceId,
            BucketStartUtc = bucketStartUtc,
            ConsumedQuantity = consumed,
            Version = version,
            UpdatedAtUtc = DateTime.UtcNow,
        };

    /// <summary>Arranges the common "one tenant, one candidate hold" discovery path. Callers configure TryExpireAsync/bucket/reservation behaviour on top.</summary>
    private void SetupSingleTenantSingleHold(
        BookingHold hold,
        IReadOnlyList<CapacityLedgerEntry> creationEntries
    )
    {
        _bookingHoldRepository
            .GetDistinctTenantIdsWithExpiredActiveHoldsAsync(
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<Guid> { _tenantId });
        _bookingHoldRepository
            .GetExpiredActiveHoldsForTenantAsync(
                _tenantId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<BookingHold> { hold });
        _bookingHoldRepository
            .TryExpireAsync(_tenantId, hold.Id, Arg.Any<CancellationToken>())
            .Returns(1);
        _ledgerRepository
            .GetByBookingHoldIdIgnoreFiltersAsync(_tenantId, hold.Id, Arg.Any<CancellationToken>())
            .Returns(creationEntries);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldDoNothing_WhenNoTenantHasExpiredHolds()
    {
        _bookingHoldRepository
            .GetDistinctTenantIdsWithExpiredActiveHoldsAsync(
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<Guid>());

        await _sut.ExecuteAsync(CancellationToken.None);

        await _bookingHoldRepository
            .DidNotReceive()
            .GetExpiredActiveHoldsForTenantAsync(
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork
            .DidNotReceive()
            .ExecuteInTransactionAsync(
                Arg.Any<
                    Func<CancellationToken, Task<Result<BookingHoldExpiryJob.ExpiryOutcome>>>
                >(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRollBackWithoutCancellation_WhenCancellationOccursDuringHoldExpiry()
    {
        var hold = ExpiredHold();
        SetupSingleTenantSingleHold(hold, Array.Empty<CapacityLedgerEntry>());
        _bookingHoldRepository
            .TryExpireAsync(_tenantId, hold.Id, Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException("synthetic cancellation"));

        Func<Task> act = () => _sut.ExecuteAsync(CancellationToken.None);

        await act.Should().ThrowAsync<OperationCanceledException>();
        await _unitOfWork.Received(1).RollbackTransactionAsync(CancellationToken.None);
        await _unitOfWork.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _ledgerRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CapacityLedgerEntry>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Happy path: a genuinely expired hold releases its bucket capacity, writes the release ledger entry + T08 history row, expires the Reservation, and releases the quota slot.</summary>
    [Fact]
    public async Task ExecuteAsync_ShouldReleaseCapacityHistoryReservationAndQuota_WhenHoldIsGenuinelyExpired()
    {
        var hold = ExpiredHold();
        var bucketStart = Utc(9, 0);
        var creationEntry = HoldCreatedEntry(hold.Id, bucketStart, delta: 2);
        SetupSingleTenantSingleHold(hold, new[] { creationEntry });

        var bucket = Bucket(bucketStart, consumed: 2, version: 3);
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
                3,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        _reservationRepository
            .TryExpireHeldReservationAsync(_tenantId, _reservationId, Arg.Any<CancellationToken>())
            .Returns(1);

        CapacityLedgerEntry? releaseEntry = null;
        await _ledgerRepository.AddAsync(
            Arg.Do<CapacityLedgerEntry>(e => releaseEntry = e),
            Arg.Any<CancellationToken>()
        );
        BookingStatusHistory? historyRow = null;
        await _historyRepository.AddAsync(
            Arg.Do<BookingStatusHistory>(h => historyRow = h),
            Arg.Any<CancellationToken>()
        );

        await _sut.ExecuteAsync(CancellationToken.None);

        await _bookingHoldRepository
            .Received(1)
            .TryExpireAsync(_tenantId, hold.Id, Arg.Any<CancellationToken>());
        await _bucketRepository
            .Received(1)
            .TryApplyDeltaIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                bucketStart,
                0,
                3,
                Arg.Any<CancellationToken>()
            );

        releaseEntry.Should().NotBeNull();
        releaseEntry!.DeltaQuantity.Should().Be(-2);
        releaseEntry.Reason.Should().Be(CapacityLedgerEntryReason.HoldExpired);
        releaseEntry.BookingHoldId.Should().Be(hold.Id);
        releaseEntry.ReservationId.Should().Be(_reservationId);
        releaseEntry.ResourceId.Should().Be(_resourceId);
        releaseEntry.BucketStartUtc.Should().Be(bucketStart);

        historyRow.Should().NotBeNull();
        historyRow!.FromStatus.Should().Be(ReservationStatus.Held);
        historyRow.ToStatus.Should().Be(ReservationStatus.Expired);
        historyRow.TransitionCode.Should().Be("T08");
        historyRow.ActorId.Should().BeNull();
        historyRow.ReservationId.Should().Be(_reservationId);

        await _reservationRepository
            .Received(1)
            .TryExpireHeldReservationAsync(_tenantId, _reservationId, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _quotaCounterService
            .Received(1)
            .ReleaseReservationAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>());
    }

    /// <summary>A hold spanning multiple buckets releases every one of them, each with its own correctly-signed ledger entry.</summary>
    [Fact]
    public async Task ExecuteAsync_ShouldReleaseEveryTouchedBucket_WhenHoldSpansMultipleBuckets()
    {
        var hold = ExpiredHold();
        var firstBucket = Utc(9, 0);
        var secondBucket = Utc(9, 30);
        var entries = new[]
        {
            HoldCreatedEntry(hold.Id, firstBucket, delta: 1),
            HoldCreatedEntry(hold.Id, secondBucket, delta: 1),
        };
        SetupSingleTenantSingleHold(hold, entries);

        _bucketRepository
            .GetExistingIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                firstBucket,
                Arg.Any<CancellationToken>()
            )
            .Returns(Bucket(firstBucket, consumed: 1, version: 0));
        _bucketRepository
            .GetExistingIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                secondBucket,
                Arg.Any<CancellationToken>()
            )
            .Returns(Bucket(secondBucket, consumed: 1, version: 0));
        _bucketRepository
            .TryApplyDeltaIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        _reservationRepository
            .TryExpireHeldReservationAsync(_tenantId, _reservationId, Arg.Any<CancellationToken>())
            .Returns(1);

        var releasedEntries = new List<CapacityLedgerEntry>();
        await _ledgerRepository.AddAsync(
            Arg.Do<CapacityLedgerEntry>(e => releasedEntries.Add(e)),
            Arg.Any<CancellationToken>()
        );

        await _sut.ExecuteAsync(CancellationToken.None);

        await _bucketRepository
            .Received(1)
            .TryApplyDeltaIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                firstBucket,
                0,
                0,
                Arg.Any<CancellationToken>()
            );
        await _bucketRepository
            .Received(1)
            .TryApplyDeltaIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                secondBucket,
                0,
                0,
                Arg.Any<CancellationToken>()
            );
        releasedEntries.Should().HaveCount(2);
        releasedEntries.Should().OnlyContain(e => e.DeltaQuantity == -1);
        await _unitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>D-24: a hold confirmed between the job's read and its CAS attempt must NOT be force-released — 0 rows affected on the hold CAS means the job takes no action at all, on anything.</summary>
    [Fact]
    public async Task ExecuteAsync_ShouldTakeNoAction_WhenHoldWasConvertedConcurrently()
    {
        var hold = ExpiredHold();
        SetupSingleTenantSingleHold(hold, Array.Empty<CapacityLedgerEntry>());
        // Simulates ConfirmReservationCommand having already flipped this hold's Status away from Active.
        _bookingHoldRepository
            .TryExpireAsync(_tenantId, hold.Id, Arg.Any<CancellationToken>())
            .Returns(0);

        await _sut.ExecuteAsync(CancellationToken.None);

        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _bucketRepository
            .DidNotReceive()
            .GetExistingIgnoreFiltersAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _ledgerRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CapacityLedgerEntry>(), Arg.Any<CancellationToken>());
        await _historyRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
        await _reservationRepository
            .DidNotReceive()
            .TryExpireHeldReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        await _quotaCounterService
            .DidNotReceive()
            .ReleaseReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>A hold already expired/released by a concurrent job run (e.g. a second instance racing the same cron tick) is a no-op, not an error — the job must not throw or log it as a failure.</summary>
    [Fact]
    public async Task ExecuteAsync_ShouldTreatConcurrentJobRunExpiry_AsANoOp_NotAnError()
    {
        var hold = ExpiredHold();
        SetupSingleTenantSingleHold(hold, Array.Empty<CapacityLedgerEntry>());
        _bookingHoldRepository
            .TryExpireAsync(_tenantId, hold.Id, Arg.Any<CancellationToken>())
            .Returns(0);

        Func<Task> act = () => _sut.ExecuteAsync(CancellationToken.None);

        await act.Should().NotThrowAsync();
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>D-24: a stale bucket version means the job takes no action on this hold — not a retry loop like the acquire side. The hold's own CAS transition (already applied) is rolled back too, never left half-applied.</summary>
    [Fact]
    public async Task ExecuteAsync_ShouldRollBackEverything_WhenBucketVersionIsStale()
    {
        var hold = ExpiredHold();
        var bucketStart = Utc(9, 0);
        var creationEntry = HoldCreatedEntry(hold.Id, bucketStart);
        SetupSingleTenantSingleHold(hold, new[] { creationEntry });

        var bucket = Bucket(bucketStart, consumed: 1, version: 5);
        _bucketRepository
            .GetExistingIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                bucketStart,
                Arg.Any<CancellationToken>()
            )
            .Returns(bucket);
        // Someone else changed the bucket between our read and our CAS attempt.
        _bucketRepository
            .TryApplyDeltaIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                bucketStart,
                Arg.Any<int>(),
                5,
                Arg.Any<CancellationToken>()
            )
            .Returns(0);

        await _sut.ExecuteAsync(CancellationToken.None);

        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _ledgerRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CapacityLedgerEntry>(), Arg.Any<CancellationToken>());
        await _historyRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
        await _reservationRepository
            .DidNotReceive()
            .TryExpireHeldReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        await _quotaCounterService
            .DidNotReceive()
            .ReleaseReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>A missing bucket row is a data anomaly, not a silent skip — the hold's whole release is aborted (rolled back) rather than under-releasing capacity and corrupting the ledger's arithmetic invariant.</summary>
    [Fact]
    public async Task ExecuteAsync_ShouldRollBackAndNotWriteLedger_WhenReferencedBucketNoLongerExists()
    {
        var hold = ExpiredHold();
        var bucketStart = Utc(9, 0);
        var creationEntry = HoldCreatedEntry(hold.Id, bucketStart);
        SetupSingleTenantSingleHold(hold, new[] { creationEntry });

        _bucketRepository
            .GetExistingIgnoreFiltersAsync(
                _tenantId,
                _resourceId,
                bucketStart,
                Arg.Any<CancellationToken>()
            )
            .Returns((ResourceCapacityBucket?)null);

        await _sut.ExecuteAsync(CancellationToken.None);

        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _ledgerRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CapacityLedgerEntry>(), Arg.Any<CancellationToken>());
        await _quotaCounterService
            .DidNotReceive()
            .ReleaseReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>Multi-tenant (R-04): a job run must process every tenant's expired holds, not just a single (e.g. TenantId==null) sweep.</summary>
    [Fact]
    public async Task ExecuteAsync_ShouldProcessEveryTenant_NotJustOne()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var reservationA = Guid.NewGuid();
        var reservationB = Guid.NewGuid();
        var holdA = new BookingHold
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            ReservationId = reservationA,
            IdempotencyKey = "a",
            Status = BookingHoldStatus.Active,
            ExpiresAtUtc = Utc(9, 0),
        };
        var holdB = new BookingHold
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            ReservationId = reservationB,
            IdempotencyKey = "b",
            Status = BookingHoldStatus.Active,
            ExpiresAtUtc = Utc(9, 0),
        };

        _bookingHoldRepository
            .GetDistinctTenantIdsWithExpiredActiveHoldsAsync(
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<Guid> { tenantA, tenantB });
        _bookingHoldRepository
            .GetExpiredActiveHoldsForTenantAsync(
                tenantA,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<BookingHold> { holdA });
        _bookingHoldRepository
            .GetExpiredActiveHoldsForTenantAsync(
                tenantB,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<BookingHold> { holdB });

        // Neither hold touches any bucket in this test — both should still expire cleanly and
        // release quota exactly once each, proving BOTH tenants were reached, not just the first.
        _bookingHoldRepository
            .TryExpireAsync(tenantA, holdA.Id, Arg.Any<CancellationToken>())
            .Returns(1);
        _bookingHoldRepository
            .TryExpireAsync(tenantB, holdB.Id, Arg.Any<CancellationToken>())
            .Returns(1);
        _ledgerRepository
            .GetByBookingHoldIdIgnoreFiltersAsync(tenantA, holdA.Id, Arg.Any<CancellationToken>())
            .Returns(new List<CapacityLedgerEntry>());
        _ledgerRepository
            .GetByBookingHoldIdIgnoreFiltersAsync(tenantB, holdB.Id, Arg.Any<CancellationToken>())
            .Returns(new List<CapacityLedgerEntry>());
        _reservationRepository
            .TryExpireHeldReservationAsync(tenantA, reservationA, Arg.Any<CancellationToken>())
            .Returns(1);
        _reservationRepository
            .TryExpireHeldReservationAsync(tenantB, reservationB, Arg.Any<CancellationToken>())
            .Returns(1);

        await _sut.ExecuteAsync(CancellationToken.None);

        await _bookingHoldRepository
            .Received(1)
            .GetExpiredActiveHoldsForTenantAsync(
                tenantA,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _bookingHoldRepository
            .Received(1)
            .GetExpiredActiveHoldsForTenantAsync(
                tenantB,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _bookingHoldRepository
            .Received(1)
            .TryExpireAsync(tenantA, holdA.Id, Arg.Any<CancellationToken>());
        await _bookingHoldRepository
            .Received(1)
            .TryExpireAsync(tenantB, holdB.Id, Arg.Any<CancellationToken>());
        await _quotaCounterService
            .Received(1)
            .ReleaseReservationAsync(tenantA, QuotaResourceType, Arg.Any<CancellationToken>());
        await _quotaCounterService
            .Received(1)
            .ReleaseReservationAsync(tenantB, QuotaResourceType, Arg.Any<CancellationToken>());
    }

    /// <summary>One tenant's processing failure must not stop other tenants from being processed in the same run.</summary>
    [Fact]
    public async Task ExecuteAsync_ShouldContinueToOtherTenants_WhenOneTenantThrows()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var reservationB = Guid.NewGuid();
        var holdB = new BookingHold
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            ReservationId = reservationB,
            IdempotencyKey = "b",
            Status = BookingHoldStatus.Active,
            ExpiresAtUtc = Utc(9, 0),
        };

        _bookingHoldRepository
            .GetDistinctTenantIdsWithExpiredActiveHoldsAsync(
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<Guid> { tenantA, tenantB });
        _bookingHoldRepository
            .GetExpiredActiveHoldsForTenantAsync(
                tenantA,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Throws(new InvalidOperationException("simulated transient failure for tenant A"));
        _bookingHoldRepository
            .GetExpiredActiveHoldsForTenantAsync(
                tenantB,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<BookingHold> { holdB });
        _bookingHoldRepository
            .TryExpireAsync(tenantB, holdB.Id, Arg.Any<CancellationToken>())
            .Returns(1);
        _ledgerRepository
            .GetByBookingHoldIdIgnoreFiltersAsync(tenantB, holdB.Id, Arg.Any<CancellationToken>())
            .Returns(new List<CapacityLedgerEntry>());
        _reservationRepository
            .TryExpireHeldReservationAsync(tenantB, reservationB, Arg.Any<CancellationToken>())
            .Returns(1);

        Func<Task> act = () => _sut.ExecuteAsync(CancellationToken.None);

        await act.Should().NotThrowAsync();
        await _quotaCounterService
            .Received(1)
            .ReleaseReservationAsync(tenantB, QuotaResourceType, Arg.Any<CancellationToken>());
    }

    /// <summary>A quota-release failure after the DB-side expiry has already committed must not roll back or throw — the capacity release stays durable; only the quota compensation is best-effort (D-22/D-23).</summary>
    [Fact]
    public async Task ExecuteAsync_ShouldNotThrowOrRollBack_WhenQuotaReleaseFailsAfterCommit()
    {
        var hold = ExpiredHold();
        SetupSingleTenantSingleHold(hold, Array.Empty<CapacityLedgerEntry>());
        _reservationRepository
            .TryExpireHeldReservationAsync(_tenantId, _reservationId, Arg.Any<CancellationToken>())
            .Returns(1);
        _quotaCounterService
            .ReleaseReservationAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Entitlements temporarily unavailable"));

        Func<Task> act = () => _sut.ExecuteAsync(CancellationToken.None);

        await act.Should().NotThrowAsync();
        await _unitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().RollbackTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>An anomalous reservation status (not Held) at expiry time is logged but does not block the capacity/quota release that has already happened — the release itself remains correct regardless.</summary>
    [Fact]
    public async Task ExecuteAsync_ShouldStillReleaseCapacityAndQuota_WhenReservationWasUnexpectedlyNotHeld()
    {
        var hold = ExpiredHold();
        SetupSingleTenantSingleHold(hold, Array.Empty<CapacityLedgerEntry>());
        // Reservation CAS affects 0 rows — should never happen today (nothing else moves a
        // Reservation off Held while its hold is still Active) but must not be fatal.
        _reservationRepository
            .TryExpireHeldReservationAsync(_tenantId, _reservationId, Arg.Any<CancellationToken>())
            .Returns(0);

        await _sut.ExecuteAsync(CancellationToken.None);

        await _unitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _quotaCounterService
            .Received(1)
            .ReleaseReservationAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>());
    }
}
