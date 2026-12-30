using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Microsoft.Extensions.Logging.Abstractions;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

/// <summary>
/// Verifies BE-035 module receipt store routing, BE-031 cache invalidation declarations, and BE-025
/// optimistic concurrency enforcement on confirmed reservation change handlers.
/// </summary>
public sealed class BookingCommandIdempotencyAndConcurrencyTests
{
    /// <summary>Ensures durable booking and guest cancellation commands bypass L1 cache via module receipt storage.</summary>
    [Fact]
    public void BookingAndGuestCommands_DeclareExpectedReceiptStoreAndCacheInvalidation()
    {
        var now = new DateTime(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
        var session = new GuestSessionData(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            now.AddHours(1)
        );

        IIdempotentCommand[] receiptCommands =
        [
            new CreateBookingDraftCommand(
                "res-1",
                "cust-1",
                null,
                null,
                now,
                now.AddHours(1),
                1,
                "k-1"
            ),
            new CreateHoldCommand("resv-1", "k-2"),
            new ConfirmReservationCommand("resv-1", "k-3", "quote-1"),
            new CheckInReservationCommand("resv-1", "k-4"),
            new CompleteReservationCommand("resv-1", "k-5"),
            new MarkReservationNoShowCommand("resv-1", "k-6", "No arrival"),
            new CancelReservationCommand("resv-1", "k-7", "Operator cancelled"),
            new RescheduleReservationCommand("resv-1", "res-1", now, now.AddHours(1), "k-8", null),
            new ChangeReservationResourceCommand(
                "resv-1",
                "res-2",
                now,
                now.AddHours(1),
                "k-9",
                null
            ),
            new CancelGuestReservationCommand(session, "Guest cancelled", "k-10"),
        ];

        foreach (var command in receiptCommands)
        {
            command
                .UsesModuleReceiptStore.Should()
                .BeTrue($"{command.GetType().Name} commits durable receipts");
            ((IInvalidatesCache)command).CachePrefixesToInvalidate.Should().NotBeEmpty();
        }

        IIdempotentCommand[] cacheBackedCommands =
        [
            new RequestBookingCommand("resv-1") { IdempotencyKey = "k-req" },
            new ExchangeGuestSessionCommand("tok-1") { IdempotencyKey = "k-ex" },
            new GenerateGuestAccessCommand("resv-1") { IdempotencyKey = "k-gen" },
            new RevokeGuestAccessCommand("resv-1") { IdempotencyKey = "k-rev" },
            new SendGuestLinkCommand("resv-1", "guest@example.com") { IdempotencyKey = "k-snd" },
        ];

        foreach (var command in cacheBackedCommands)
        {
            command
                .UsesModuleReceiptStore.Should()
                .BeFalse($"{command.GetType().Name} uses shared L1 cache");
            ((IInvalidatesCache)command).CachePrefixesToInvalidate.Should().NotBeEmpty();
        }
    }

    /// <summary>Ensures rescheduling rejects stale RowVersion tokens before touching capacity or transactions.</summary>
    [Fact]
    public async Task Reschedule_WhenRowVersionStale_ReturnsConcurrencyConflict()
    {
        var harness = new ConcurrencyHarness();
        var command = new RescheduleReservationCommand(
            ConcurrencyHarness.EncReservationId,
            ConcurrencyHarness.EncSourceResourceId,
            harness.TargetStartUtc,
            harness.TargetEndUtc,
            "resched-stale-1",
            null
        )
        {
            RowVersion = [9, 9, 9, 9],
        };

        var result = await harness
            .CreateRescheduleHandler()
            .Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await harness.UnitOfWork.DidNotReceiveWithAnyArgs().BeginTransactionAsync(default);
        await harness
            .Availability.DidNotReceiveWithAnyArgs()
            .ResolveAsync(default, default, default);
    }

    /// <summary>Ensures resource reassignment rejects stale RowVersion tokens before touching capacity or transactions.</summary>
    [Fact]
    public async Task ChangeResource_WhenRowVersionStale_ReturnsConcurrencyConflict()
    {
        var harness = new ConcurrencyHarness();
        var command = new ChangeReservationResourceCommand(
            ConcurrencyHarness.EncReservationId,
            ConcurrencyHarness.EncTargetResourceId,
            harness.SourceStartUtc,
            harness.SourceEndUtc,
            "change-stale-1",
            null
        )
        {
            RowVersion = [5, 6, 7, 8],
        };

        var result = await harness
            .CreateChangeResourceHandler()
            .Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await harness.UnitOfWork.DidNotReceiveWithAnyArgs().BeginTransactionAsync(default);
    }

    /// <summary>Ensures matching RowVersion succeeds and null RowVersion preserves backward compatibility.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangeResource_WithMatchingOrNullRowVersion_Succeeds(bool supplyMatchingToken)
    {
        var harness = new ConcurrencyHarness();
        var command = new ChangeReservationResourceCommand(
            ConcurrencyHarness.EncReservationId,
            ConcurrencyHarness.EncTargetResourceId,
            harness.SourceStartUtc,
            harness.SourceEndUtc,
            supplyMatchingToken ? "change-match-1" : "change-null-1",
            null
        )
        {
            RowVersion = supplyMatchingToken ? [1, 2, 3, 4] : null,
        };

        var result = await harness
            .CreateChangeResourceHandler()
            .Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await harness.UnitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    private sealed class ConcurrencyHarness
    {
        public const string EncReservationId = "enc-resv-1";
        public const string EncSourceResourceId = "enc-src-1";
        public const string EncTargetResourceId = "enc-tgt-1";

        private readonly Guid _tenantId = Guid.NewGuid();
        private readonly Guid _reservationId = Guid.NewGuid();
        private readonly Guid _sourceResourceId = Guid.NewGuid();
        private readonly Guid _targetResourceId = Guid.NewGuid();
        public readonly DateTime SourceStartUtc = new(2026, 11, 20, 10, 0, 0, DateTimeKind.Utc);
        public readonly DateTime SourceEndUtc = new(2026, 11, 20, 11, 0, 0, DateTimeKind.Utc);
        public readonly DateTime TargetStartUtc = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        public readonly DateTime TargetEndUtc = new(2026, 11, 20, 13, 0, 0, DateTimeKind.Utc);

        private readonly IReservationRepository _reservations =
            Substitute.For<IReservationRepository>();
        private readonly ISchedulableResourceRepository _resources =
            Substitute.For<ISchedulableResourceRepository>();
        private readonly IBookingIdempotencyRecordRepository _idempotency =
            Substitute.For<IBookingIdempotencyRecordRepository>();
        private readonly IBookingStatusHistoryRepository _history =
            Substitute.For<IBookingStatusHistoryRepository>();
        private readonly ICapacityLedgerEntryRepository _ledger =
            Substitute.For<ICapacityLedgerEntryRepository>();
        private readonly ICapacityTransferCoordinator _transfer =
            Substitute.For<ICapacityTransferCoordinator>();
        private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
        private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
        private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
        private readonly IPriceSnapshotCaptureService _priceSnapshots =
            Substitute.For<IPriceSnapshotCaptureService>();

        public IAvailabilityProjectionResolver Availability { get; } =
            Substitute.For<IAvailabilityProjectionResolver>();
        public IVenueUnitOfWork UnitOfWork { get; } = Substitute.For<IVenueUnitOfWork>();

        public ConcurrencyHarness()
        {
            UnitOfWork.ConfigureExecuteInTransaction<Result<ReservationLifecycleActionResult>>();
            _currentUser.EffectiveTenantId.Returns(_tenantId);
            _currentUser.Id.Returns(Guid.NewGuid());
            _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
            _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
            _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
            _ids.TryDecrypt(EncReservationId).Returns(_reservationId);
            _ids.TryDecrypt(EncSourceResourceId).Returns(_sourceResourceId);
            _ids.TryDecrypt(EncTargetResourceId).Returns(_targetResourceId);
            _ids.Encrypt(_reservationId).Returns(EncReservationId);

            var reservation = new Reservation
            {
                Id = _reservationId,
                TenantId = _tenantId,
                ReservationNumber = "RES-CONC-01",
                ResourceId = _sourceResourceId,
                RequestedStartUtc = SourceStartUtc,
                RequestedEndUtc = SourceEndUtc,
                Quantity = 1,
                CustomerContactId = Guid.NewGuid(),
                BookerContactId = Guid.NewGuid(),
                PayerContactId = Guid.NewGuid(),
                RowVersion = [1, 2, 3, 4],
            };
            reservation.TransitionTo(ReservationStatus.Held);
            reservation.TransitionTo(ReservationStatus.Confirmed);
            _reservations
                .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
                .Returns(reservation);
            _reservations
                .TryUpdateConfirmedAllocationAsync(
                    _reservationId,
                    _sourceResourceId,
                    SourceStartUtc,
                    SourceEndUtc,
                    _targetResourceId,
                    SourceStartUtc,
                    SourceEndUtc,
                    Arg.Any<CancellationToken>()
                )
                .Returns(1);

            _resources
                .GetByIdAsync(_sourceResourceId, Arg.Any<CancellationToken>())
                .Returns(MakeResource(_sourceResourceId));
            _resources
                .GetByIdAsync(_targetResourceId, Arg.Any<CancellationToken>())
                .Returns(MakeResource(_targetResourceId));

            Availability
                .ResolveAsync(
                    _targetResourceId,
                    Arg.Any<TimeInterval>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(ci =>
                    Result.Success(
                        new AvailabilityProjection(_targetResourceId, [ci.ArgAt<TimeInterval>(1)])
                    )
                );
            _transfer
                .TryTransferAsync(
                    _tenantId,
                    reservation,
                    Arg.Any<SchedulableResource>(),
                    Arg.Any<TimeInterval>(),
                    Arg.Any<AvailabilityProjection>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(ci =>
                    Result.Success(
                        new CapacityTransferOutcome(
                            ConflictEvaluation.Allowed(
                                _targetResourceId,
                                ci.ArgAt<TimeInterval>(3),
                                "Allowed"
                            ),
                            Array.Empty<ResourceBucketKey>(),
                            Array.Empty<ResourceBucketKey>()
                        )
                    )
                );
        }

        public RescheduleReservationCommandHandler CreateRescheduleHandler() =>
            new(
                _reservations,
                _resources,
                _idempotency,
                _history,
                _ledger,
                Availability,
                _transfer,
                _ids,
                UnitOfWork,
                _localizer,
                _currentUser,
                NullLogger<RescheduleReservationCommandHandler>.Instance,
                VenueOperationalScopeGuardTestDouble.Allow(),
                _priceSnapshots
            );

        public ChangeReservationResourceCommandHandler CreateChangeResourceHandler() =>
            new(
                _reservations,
                _resources,
                _idempotency,
                _history,
                _ledger,
                Availability,
                _transfer,
                _ids,
                UnitOfWork,
                _localizer,
                _currentUser,
                NullLogger<ChangeReservationResourceCommandHandler>.Instance,
                VenueOperationalScopeGuardTestDouble.Allow(),
                _priceSnapshots
            );

        private SchedulableResource MakeResource(Guid id) =>
            new()
            {
                Id = id,
                TenantId = _tenantId,
                Name = $"Court-{id:N}",
                PublicationStatus = PublicationStatus.Published,
                Capacity = new CapacityPolicy
                {
                    MaxConcurrentUsage = 1,
                    OverbookingAllowed = false,
                },
            };
    }
}
