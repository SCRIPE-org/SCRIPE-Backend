using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using NSubstitute.ExceptionExtensions;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

/// <summary>
/// Venue Operator Slice 5. These tests keep each operator action explicit while proving the shared
/// lifecycle discipline: trusted tenant/permission re-check, domain source-state guard, reservation
/// CAS as the linearization point, same-transaction history/idempotency, and a single terminal
/// capacity release. T11 partial fulfillment and T16 attendance correction are intentionally absent.
/// </summary>
public sealed class ReservationLifecycleActionCommandHandlerTests
{
    private const string EncryptedReservationId = "encrypted-reservation-id";
    private const string IdempotencyKey = "operator-action-key-1";
    private const string NoShowReason = "Customer did not arrive";
    private static readonly DateTime BucketStartUtc = new(2026, 9, 11, 10, 0, 0, DateTimeKind.Utc);

    public enum Operation
    {
        CheckIn,
        Complete,
        NoShow,
    }

    [Theory]
    [InlineData(Operation.CheckIn)]
    [InlineData(Operation.Complete)]
    [InlineData(Operation.NoShow)]
    public void Command_IsVenueFeatureGated_AndInvalidatesReservationReads(Operation operation)
    {
        var command = CreateCommand(operation);

        command.Should().BeAssignableTo<IRequireFeature>();
        ((IRequireFeature)command).RequiredFeatureName.Should().Be("Venue.Enabled");
        command.Should().BeAssignableTo<IInvalidatesCache>();
        ((IInvalidatesCache)command).CachePrefixesToInvalidate.Should().Contain("Reservations:");
    }

    [Fact]
    public async Task CheckIn_FromConfirmed_WritesT09Once_AndKeepsCapacityAllocated()
    {
        var fixture = new Fixture(ReservationStatus.Confirmed);

        var result = await fixture.HandleAsync(Operation.CheckIn);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(nameof(ReservationStatus.CheckedIn));
        await fixture
            .Reservations.Received(1)
            .TryTransitionStatusAsync(
                fixture.ReservationId,
                ReservationStatus.Confirmed,
                ReservationStatus.CheckedIn,
                Arg.Any<CancellationToken>()
            );
        await fixture
            .History.Received(1)
            .AddAsync(
                Arg.Is<BookingStatusHistory>(history =>
                    history.TenantId == fixture.TenantId
                    && history.ReservationId == fixture.ReservationId
                    && history.FromStatus == ReservationStatus.Confirmed
                    && history.ToStatus == ReservationStatus.CheckedIn
                    && history.TransitionCode == "T09"
                    && history.Reason == null
                    && history.ActorId == fixture.ActorId
                ),
                Arg.Any<CancellationToken>()
            );
        await fixture
            .Ledger.DidNotReceive()
            .GetAllocationEntriesByReservationIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        await fixture
            .Buckets.DidNotReceive()
            .TryApplyDeltaAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            );
        await fixture.UnitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Complete_FromCheckedIn_WritesT10_AndReleasesCapacityExactlyOnce()
    {
        var fixture = new Fixture(ReservationStatus.CheckedIn);

        var result = await fixture.HandleAsync(Operation.Complete);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(nameof(ReservationStatus.Completed));
        await fixture
            .Reservations.Received(1)
            .TryTransitionStatusAsync(
                fixture.ReservationId,
                ReservationStatus.CheckedIn,
                ReservationStatus.Completed,
                Arg.Any<CancellationToken>()
            );
        await fixture.AssertSingleTerminalReleaseAsync(
            CapacityLedgerEntryReason.ReservationCompleted,
            "T10",
            ReservationStatus.CheckedIn,
            ReservationStatus.Completed,
            expectedReason: null
        );
    }

    [Fact]
    public async Task MarkNoShow_FromConfirmed_WritesReasonedT12_AndReleasesCapacityExactlyOnce()
    {
        var fixture = new Fixture(ReservationStatus.Confirmed);

        var result = await fixture.HandleAsync(Operation.NoShow);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(nameof(ReservationStatus.NoShow));
        await fixture
            .Reservations.Received(1)
            .TryTransitionStatusAsync(
                fixture.ReservationId,
                ReservationStatus.Confirmed,
                ReservationStatus.NoShow,
                Arg.Any<CancellationToken>()
            );
        await fixture.AssertSingleTerminalReleaseAsync(
            CapacityLedgerEntryReason.ReservationMarkedNoShow,
            "T12",
            ReservationStatus.Confirmed,
            ReservationStatus.NoShow,
            NoShowReason
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task MarkNoShow_RequiresAReason_BeforeAnyMutation(string reason)
    {
        var fixture = new Fixture(ReservationStatus.Confirmed);

        var result = await fixture.HandleAsync(Operation.NoShow, reason: reason);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await fixture
            .Reservations.DidNotReceive()
            .TryTransitionStatusAsync(
                Arg.Any<Guid>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<CancellationToken>()
            );
        await fixture
            .UnitOfWork.DidNotReceive()
            .BeginTransactionAsync(Arg.Any<CancellationToken>());
        await fixture
            .History.DidNotReceive()
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MarkNoShow_RejectsAnOversizedReason_BeforeAnyMutation()
    {
        var fixture = new Fixture(ReservationStatus.Confirmed);

        var result = await fixture.HandleAsync(Operation.NoShow, reason: new string('x', 1001));

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.MaxLength);
        await fixture
            .Reservations.DidNotReceive()
            .TryTransitionStatusAsync(
                Arg.Any<Guid>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<CancellationToken>()
            );
        await fixture
            .UnitOfWork.DidNotReceive()
            .BeginTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MarkNoShow_TrimsTheReasonStoredInHistory()
    {
        var fixture = new Fixture(ReservationStatus.Confirmed);

        var result = await fixture.HandleAsync(Operation.NoShow, reason: $"  {NoShowReason}  ");

        result.IsSuccess.Should().BeTrue();
        await fixture
            .History.Received(1)
            .AddAsync(
                Arg.Is<BookingStatusHistory>(history => history.Reason == NoShowReason),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(Operation.CheckIn, ReservationStatus.Draft)]
    [InlineData(Operation.CheckIn, ReservationStatus.CheckedIn)]
    [InlineData(Operation.CheckIn, ReservationStatus.NoShow)]
    [InlineData(Operation.Complete, ReservationStatus.Confirmed)]
    [InlineData(Operation.Complete, ReservationStatus.Completed)]
    [InlineData(Operation.NoShow, ReservationStatus.Draft)]
    [InlineData(Operation.NoShow, ReservationStatus.CheckedIn)]
    [InlineData(Operation.NoShow, ReservationStatus.NoShow)]
    public async Task Action_RejectsAnInvalidSourceState_WithoutSideEffects(
        Operation operation,
        ReservationStatus source
    )
    {
        var fixture = new Fixture(source);

        var result = await fixture.HandleAsync(operation);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await fixture
            .Reservations.DidNotReceive()
            .TryTransitionStatusAsync(
                Arg.Any<Guid>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<CancellationToken>()
            );
        await fixture
            .History.DidNotReceive()
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
        await fixture
            .Ledger.DidNotReceive()
            .AddAsync(Arg.Any<CapacityLedgerEntry>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(Operation.CheckIn, "reservations.check-in")]
    [InlineData(Operation.Complete, "reservations.complete")]
    [InlineData(Operation.NoShow, "reservations.no-show")]
    public async Task Action_RequiresItsOwnPermission(Operation operation, string permission)
    {
        var fixture = new Fixture(SourceFor(operation));
        fixture.CurrentUser.HasPermission(permission).Returns(false);

        var result = await fixture.HandleAsync(operation);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await fixture
            .Reservations.DidNotReceive()
            .TryTransitionStatusAsync(
                Arg.Any<Guid>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(Operation.CheckIn)]
    [InlineData(Operation.Complete)]
    [InlineData(Operation.NoShow)]
    public async Task Action_FailsClosed_WhenTenantContextIsMissing(Operation operation)
    {
        var fixture = new Fixture(SourceFor(operation));
        fixture.CurrentUser.EffectiveTenantId.Returns((Guid?)null);

        var result = await fixture.HandleAsync(operation);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await fixture
            .Reservations.DidNotReceive()
            .TryTransitionStatusAsync(
                Arg.Any<Guid>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(Operation.CheckIn)]
    [InlineData(Operation.Complete)]
    [InlineData(Operation.NoShow)]
    public async Task Action_CannotObserveAnotherTenantsReservation(Operation operation)
    {
        var fixture = new Fixture(SourceFor(operation));
        fixture
            .Reservations.GetByIdAsync(fixture.ReservationId, Arg.Any<CancellationToken>())
            .Returns((Reservation?)null);

        var result = await fixture.HandleAsync(operation);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await fixture
            .Reservations.DidNotReceive()
            .TryTransitionStatusAsync(
                Arg.Any<Guid>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(Operation.CheckIn)]
    [InlineData(Operation.Complete)]
    [InlineData(Operation.NoShow)]
    public async Task Action_WhenReservationCasLoses_ReturnsConflictAndWritesNothing(
        Operation operation
    )
    {
        var fixture = new Fixture(SourceFor(operation));
        fixture
            .Reservations.TryTransitionStatusAsync(
                fixture.ReservationId,
                SourceFor(operation),
                TargetFor(operation),
                Arg.Any<CancellationToken>()
            )
            .Returns(0);

        var result = await fixture.HandleAsync(operation);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await fixture.UnitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await fixture
            .UnitOfWork.DidNotReceive()
            .CommitTransactionAsync(Arg.Any<CancellationToken>());
        await fixture
            .History.DidNotReceive()
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
        await fixture
            .Ledger.DidNotReceive()
            .AddAsync(Arg.Any<CapacityLedgerEntry>(), Arg.Any<CancellationToken>());
        await fixture
            .Idempotency.DidNotReceive()
            .AddAsync(Arg.Any<BookingIdempotencyRecord>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(Operation.CheckIn)]
    [InlineData(Operation.Complete)]
    [InlineData(Operation.NoShow)]
    public async Task RepeatedAction_WithTheSameIdempotencyKey_ReplaysWithoutDuplicateEffects(
        Operation operation
    )
    {
        var fixture = new Fixture(SourceFor(operation));
        BookingIdempotencyRecord? persisted = null;
        await fixture.Idempotency.AddAsync(
            Arg.Do<BookingIdempotencyRecord>(record => persisted = record),
            Arg.Any<CancellationToken>()
        );

        var first = await fixture.HandleAsync(operation);
        persisted.Should().NotBeNull();
        fixture
            .Idempotency.GetAsync(
                OperationName(operation),
                IdempotencyKey,
                Arg.Any<CancellationToken>()
            )
            .Returns(persisted);

        var replay = await fixture.HandleAsync(operation);

        replay.Should().BeEquivalentTo(first);
        await fixture
            .Reservations.Received(1)
            .TryTransitionStatusAsync(
                fixture.ReservationId,
                SourceFor(operation),
                TargetFor(operation),
                Arg.Any<CancellationToken>()
            );
        await fixture
            .History.Received(1)
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
        await fixture
            .Idempotency.Received(1)
            .AddAsync(Arg.Any<BookingIdempotencyRecord>(), Arg.Any<CancellationToken>());
        if (operation != Operation.CheckIn)
        {
            await fixture
                .Ledger.Received(2)
                .AddAsync(
                    Arg.Is<CapacityLedgerEntry>(entry => entry.DeltaQuantity == -Fixture.Quantity),
                    Arg.Any<CancellationToken>()
                );
        }
    }

    [Fact]
    public async Task RepeatedNoShowAction_WithChangedReasonConflictsWithoutRepeatingEffects()
    {
        var fixture = new Fixture(ReservationStatus.Confirmed);
        BookingIdempotencyRecord? persisted = null;
        fixture
            .Idempotency.AddAsync(Arg.Any<BookingIdempotencyRecord>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                persisted = call.Arg<BookingIdempotencyRecord>();
                return Task.FromResult(persisted);
            });

        var first = await fixture.HandleAsync(Operation.NoShow, NoShowReason);
        persisted.Should().NotBeNull();
        fixture
            .Idempotency.GetAsync(
                OperationName(Operation.NoShow),
                IdempotencyKey,
                Arg.Any<CancellationToken>()
            )
            .Returns(persisted);

        var retry = await fixture.HandleAsync(Operation.NoShow, "A different reason");

        first.IsSuccess.Should().BeTrue();
        retry.IsSuccess.Should().BeFalse();
        retry.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await fixture
            .Reservations.Received(1)
            .TryTransitionStatusAsync(
                fixture.ReservationId,
                ReservationStatus.Confirmed,
                ReservationStatus.NoShow,
                Arg.Any<CancellationToken>()
            );
        await fixture
            .History.Received(1)
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(Operation.CheckIn)]
    [InlineData(Operation.Complete)]
    [InlineData(Operation.NoShow)]
    public async Task RepeatedAction_DeniesCachedReplay_WhenCurrentScopeWasRevoked(
        Operation operation
    )
    {
        var fixture = new Fixture(SourceFor(operation), allowScope: false);
        var cached = BookingIdempotencyRecordMapper.ToRecord(
            fixture.TenantId,
            OperationName(operation),
            IdempotencyKey,
            Result.Success(
                new ReservationLifecycleActionResult(
                    EncryptedReservationId,
                    TargetFor(operation).ToString()
                )
            )
        );
        fixture
            .Idempotency.GetAsync(
                OperationName(operation),
                IdempotencyKey,
                Arg.Any<CancellationToken>()
            )
            .Returns(cached);

        var result = await fixture.HandleAsync(operation);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await fixture
            .Idempotency.DidNotReceive()
            .GetAsync(OperationName(operation), IdempotencyKey, Arg.Any<CancellationToken>());
        await fixture
            .Reservations.DidNotReceive()
            .TryTransitionStatusAsync(
                Arg.Any<Guid>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task PostCasFailure_RollsBackInsteadOfCommittingPartialHistory()
    {
        var fixture = new Fixture(ReservationStatus.Confirmed);
        fixture
            .History.AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("history store unavailable"));

        var act = () => fixture.HandleAsync(Operation.CheckIn);

        await act.Should().ThrowAsync<InvalidOperationException>();
        await fixture
            .Reservations.Received(1)
            .TryTransitionStatusAsync(
                fixture.ReservationId,
                ReservationStatus.Confirmed,
                ReservationStatus.CheckedIn,
                Arg.Any<CancellationToken>()
            );
        await fixture.UnitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await fixture
            .UnitOfWork.DidNotReceive()
            .CommitTransactionAsync(Arg.Any<CancellationToken>());
        await fixture
            .Idempotency.DidNotReceive()
            .AddAsync(Arg.Any<BookingIdempotencyRecord>(), Arg.Any<CancellationToken>());
    }

    private static object CreateCommand(Operation operation) =>
        operation switch
        {
            Operation.CheckIn => new CheckInReservationCommand(
                EncryptedReservationId,
                IdempotencyKey
            ),
            Operation.Complete => new CompleteReservationCommand(
                EncryptedReservationId,
                IdempotencyKey
            ),
            Operation.NoShow => new MarkReservationNoShowCommand(
                EncryptedReservationId,
                IdempotencyKey,
                NoShowReason
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private static ReservationStatus SourceFor(Operation operation) =>
        operation switch
        {
            Operation.CheckIn => ReservationStatus.Confirmed,
            Operation.Complete => ReservationStatus.CheckedIn,
            Operation.NoShow => ReservationStatus.Confirmed,
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private static ReservationStatus TargetFor(Operation operation) =>
        operation switch
        {
            Operation.CheckIn => ReservationStatus.CheckedIn,
            Operation.Complete => ReservationStatus.Completed,
            Operation.NoShow => ReservationStatus.NoShow,
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private static string OperationName(Operation operation) =>
        operation switch
        {
            Operation.CheckIn => "ResourceSchedulingBooking.CheckInReservation",
            Operation.Complete => "ResourceSchedulingBooking.CompleteReservation",
            Operation.NoShow => "ResourceSchedulingBooking.MarkReservationNoShow",
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private sealed class Fixture
    {
        public readonly Guid TenantId = Guid.NewGuid();
        public readonly Guid ActorId = Guid.NewGuid();
        public readonly Guid ReservationId = Guid.NewGuid();
        public readonly Guid ResourceId = Guid.NewGuid();
        public const int Quantity = 2;

        public IReservationRepository Reservations { get; } =
            Substitute.For<IReservationRepository>();
        public IBookingIdempotencyRecordRepository Idempotency { get; } =
            Substitute.For<IBookingIdempotencyRecordRepository>();
        public IBookingStatusHistoryRepository History { get; } =
            Substitute.For<IBookingStatusHistoryRepository>();
        public ICapacityLedgerEntryRepository Ledger { get; } =
            Substitute.For<ICapacityLedgerEntryRepository>();
        public IResourceCapacityBucketRepository Buckets { get; } =
            Substitute.For<IResourceCapacityBucketRepository>();
        public IIdEncryptionService IdEncryption { get; } = Substitute.For<IIdEncryptionService>();
        public IVenueUnitOfWork UnitOfWork { get; } = Substitute.For<IVenueUnitOfWork>();
        public ILocalizer Localizer { get; } = Substitute.For<ILocalizer>();
        public ICurrentUser CurrentUser { get; } = Substitute.For<ICurrentUser>();
        public ISchedulableResourceRepository Resources { get; } =
            Substitute.For<ISchedulableResourceRepository>();
        public VenueOperationalScopeGuard Scope { get; }

        public Fixture(ReservationStatus source, bool allowScope = true)
        {
            UnitOfWork.ConfigureExecuteInTransaction<Result<ReservationLifecycleActionResult>>();
            Scope = allowScope
                ? VenueOperationalScopeGuardTestDouble.Allow()
                : VenueOperationalScopeGuardTestDouble.Deny();
            CurrentUser.EffectiveTenantId.Returns(TenantId);
            CurrentUser.Id.Returns(ActorId);
            CurrentUser.HasPermission(Arg.Any<string>()).Returns(true);
            IdEncryption.TryDecrypt(EncryptedReservationId).Returns(ReservationId);
            IdEncryption.Encrypt(ReservationId).Returns(EncryptedReservationId);
            Localizer[Arg.Any<string>()].Returns("localized message");
            Localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");

            Reservations
                .GetByIdAsync(ReservationId, Arg.Any<CancellationToken>())
                .Returns(CreateReservation(source));
            Resources
                .GetByIdAsync(ResourceId, Arg.Any<CancellationToken>())
                .Returns(
                    new SchedulableResource
                    {
                        Id = ResourceId,
                        TenantId = TenantId,
                        Name = "Court 1",
                    }
                );
            Reservations
                .TryTransitionStatusAsync(
                    ReservationId,
                    Arg.Any<ReservationStatus>(),
                    Arg.Any<ReservationStatus>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(1);
            Idempotency
                .GetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns((BookingIdempotencyRecord?)null);

            var acquisition = new CapacityLedgerEntry
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                ResourceId = ResourceId,
                ReservationId = ReservationId,
                BucketStartUtc = BucketStartUtc,
                DeltaQuantity = Quantity,
                Reason = CapacityLedgerEntryReason.HoldCreated,
            };
            Ledger
                .GetAllocationEntriesByReservationIdAsync(
                    ReservationId,
                    Arg.Any<CancellationToken>()
                )
                .Returns(new[] { acquisition });
            Buckets
                .GetExistingAsync(
                    TenantId,
                    ResourceId,
                    Arg.Any<DateTime>(),
                    Arg.Any<CancellationToken>()
                )
                .Returns(call => new ResourceCapacityBucket
                {
                    Id = Guid.NewGuid(),
                    TenantId = TenantId,
                    ResourceId = ResourceId,
                    BucketStartUtc = call.ArgAt<DateTime>(2),
                    ConsumedQuantity = Quantity,
                    Version = 7,
                });
            Buckets
                .TryApplyDeltaAsync(
                    TenantId,
                    ResourceId,
                    Arg.Any<DateTime>(),
                    0,
                    7,
                    Arg.Any<CancellationToken>()
                )
                .Returns(1);
        }

        public Task<Result<ReservationLifecycleActionResult>> HandleAsync(
            Operation operation,
            string reason = NoShowReason,
            CancellationToken ct = default
        ) =>
            operation switch
            {
                Operation.CheckIn => new CheckInReservationCommandHandler(
                    Reservations,
                    Idempotency,
                    History,
                    Ledger,
                    Buckets,
                    IdEncryption,
                    UnitOfWork,
                    Localizer,
                    CurrentUser,
                    Substitute.For<ILogger<CheckInReservationCommandHandler>>(),
                    Resources,
                    Scope
                ).Handle(new CheckInReservationCommand(EncryptedReservationId, IdempotencyKey), ct),
                Operation.Complete => new CompleteReservationCommandHandler(
                    Reservations,
                    Idempotency,
                    History,
                    Ledger,
                    Buckets,
                    IdEncryption,
                    UnitOfWork,
                    Localizer,
                    CurrentUser,
                    Substitute.For<ILogger<CompleteReservationCommandHandler>>(),
                    Resources,
                    Scope
                ).Handle(
                    new CompleteReservationCommand(EncryptedReservationId, IdempotencyKey),
                    ct
                ),
                Operation.NoShow => new MarkReservationNoShowCommandHandler(
                    Reservations,
                    Idempotency,
                    History,
                    Ledger,
                    Buckets,
                    IdEncryption,
                    UnitOfWork,
                    Localizer,
                    CurrentUser,
                    Substitute.For<ILogger<MarkReservationNoShowCommandHandler>>(),
                    Resources,
                    Scope
                ).Handle(
                    new MarkReservationNoShowCommand(
                        EncryptedReservationId,
                        IdempotencyKey,
                        reason
                    ),
                    ct
                ),
                _ => throw new ArgumentOutOfRangeException(nameof(operation)),
            };

        public async Task AssertSingleTerminalReleaseAsync(
            CapacityLedgerEntryReason releaseReason,
            string transitionCode,
            ReservationStatus from,
            ReservationStatus to,
            string? expectedReason
        )
        {
            await Buckets
                .Received(2)
                .TryApplyDeltaAsync(
                    TenantId,
                    ResourceId,
                    Arg.Any<DateTime>(),
                    0,
                    7,
                    Arg.Any<CancellationToken>()
                );
            await Ledger
                .Received(2)
                .AddAsync(
                    Arg.Is<CapacityLedgerEntry>(entry =>
                        entry.TenantId == TenantId
                        && entry.ResourceId == ResourceId
                        && entry.ReservationId == ReservationId
                        && entry.DeltaQuantity == -Quantity
                        && entry.Reason == releaseReason
                    ),
                    Arg.Any<CancellationToken>()
                );
            await History
                .Received(1)
                .AddAsync(
                    Arg.Is<BookingStatusHistory>(history =>
                        history.TenantId == TenantId
                        && history.ReservationId == ReservationId
                        && history.FromStatus == from
                        && history.ToStatus == to
                        && history.TransitionCode == transitionCode
                        && history.Reason == expectedReason
                        && history.ActorId == ActorId
                    ),
                    Arg.Any<CancellationToken>()
                );
            await UnitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
        }

        private Reservation CreateReservation(ReservationStatus status)
        {
            var reservation = new Reservation
            {
                Id = ReservationId,
                TenantId = TenantId,
                ResourceId = ResourceId,
                ReservationNumber = "RES-20260911-LIVE01",
                RequestedStartUtc = BucketStartUtc,
                RequestedEndUtc = BucketStartUtc.AddHours(1),
                Quantity = Quantity,
                CustomerContactId = Guid.NewGuid(),
                BookerContactId = Guid.NewGuid(),
                PayerContactId = Guid.NewGuid(),
            };

            foreach (
                var step in status switch
                {
                    ReservationStatus.Draft => Array.Empty<ReservationStatus>(),
                    ReservationStatus.Confirmed =>
                    [
                        ReservationStatus.Held,
                        ReservationStatus.Confirmed,
                    ],
                    ReservationStatus.CheckedIn =>
                    [
                        ReservationStatus.Held,
                        ReservationStatus.Confirmed,
                        ReservationStatus.CheckedIn,
                    ],
                    ReservationStatus.Completed =>
                    [
                        ReservationStatus.Held,
                        ReservationStatus.Confirmed,
                        ReservationStatus.CheckedIn,
                        ReservationStatus.Completed,
                    ],
                    ReservationStatus.NoShow =>
                    [
                        ReservationStatus.Held,
                        ReservationStatus.Confirmed,
                        ReservationStatus.NoShow,
                    ],
                    _ => throw new ArgumentOutOfRangeException(
                        nameof(status),
                        status,
                        "Test path not configured."
                    ),
                }
            )
            {
                reservation.TransitionTo(step);
            }

            return reservation;
        }
    }
}
