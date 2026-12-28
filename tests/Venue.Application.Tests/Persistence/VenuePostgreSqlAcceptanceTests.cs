using System.Data.Common;
using System.Net;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Events;
using Core.Domain.Primitives;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TestCommon.Persistence;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.BackgroundJobs;
using Venue.Infrastructure.Persistence;
using Venue.Infrastructure.Persistence.Repositories;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// PostgreSQL acceptance for the Venue lifecycle transaction and durable idempotency receipt.
/// Runs only against the explicitly approved scratch database on loopback or an allowlisted development host.
/// </summary>
public sealed class VenuePostgreSqlAcceptanceTests
{
    private static readonly JsonSerializerOptions OutboxJsonOptions = new(
        JsonSerializerDefaults.Web
    );
    public const string ConnectionVariable = "SCRIPE_VENUE_POSTGRESQL_TEST";
    public const string ApprovedDevelopmentHostVariable =
        "SCRIPE_VENUE_POSTGRESQL_APPROVED_TEST_HOST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_VENUE_TEST";
    private const string EncryptedReservationId = "venue-postgresql-acceptance-reservation";

    [VenuePostgreSqlFact]
    public async Task Create_draft_same_key_concurrency_and_payload_conflict_are_atomic()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var key = $"pg-draft-{Guid.NewGuid():N}";
        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (var seed = CreateContext(connectionString, tenantId, actorId))
            {
                seed.SchedulableResources.Add(
                    new SchedulableResource
                    {
                        Id = resourceId,
                        TenantId = tenantId,
                        FacilityResourceProfileId = Guid.NewGuid(),
                        Name = "Synthetic idempotency draft resource",
                        PublicationStatus = PublicationStatus.Published,
                    }
                );
                await seed.SaveChangesAsync();
            }

            var saveBarrier = new TwoSaveBarrierInterceptor();
            var command = new CreateBookingDraftCommand(
                "encrypted-resource",
                "encrypted-contact",
                null,
                null,
                new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc),
                1,
                key
            );

            var firstTask = ExecuteDraftAsync(
                connectionString,
                tenantId,
                actorId,
                resourceId,
                contactId,
                command,
                saveBarrier
            );
            var secondTask = ExecuteDraftAsync(
                connectionString,
                tenantId,
                actorId,
                resourceId,
                contactId,
                command,
                saveBarrier
            );
            var results = await Task.WhenAll(firstTask, secondTask);

            Assert.All(results, result => Assert.True(result.IsSuccess));
            Assert.Equal(results[0].Value, results[1].Value);

            await using (var verification = CreateContext(connectionString, tenantId, actorId))
            {
                var reservations = await verification
                    .Reservations.AsNoTracking()
                    .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                    .ToListAsync();
                Assert.Single(reservations);
                Assert.Single(
                    await verification
                        .BookingStatusHistories.AsNoTracking()
                        .Where(row =>
                            row.TenantId == tenantId
                            && row.ReservationId == reservations[0].Id
                            && row.TransitionCode == "T01"
                        )
                        .ToListAsync()
                );
                Assert.Single(
                    await verification
                        .BookingIdempotencyRecords.AsNoTracking()
                        .Where(row =>
                            row.TenantId == tenantId
                            && row.OperationName == "ResourceSchedulingBooking.CreateBookingDraft"
                            && row.Key == key
                        )
                        .ToListAsync()
                );
            }

            var changedPayload = command with { Quantity = 2 };
            var conflict = await ExecuteDraftAsync(
                connectionString,
                tenantId,
                actorId,
                resourceId,
                contactId,
                changedPayload
            );
            Assert.False(conflict.IsSuccess);
            Assert.Equal(ErrorCodes.OperationConflict, conflict.Error.Code);
        }
        finally
        {
            await RemoveDraftRowsAsync(connectionString, tenantId, resourceId, key);
        }
    }

    [VenuePostgreSqlFact]
    public async Task First_use_capacity_bucket_concurrency_returns_the_unique_winner()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var bucketStartUtc = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc);

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (var seed = CreateContext(connectionString, tenantId, actorId))
            {
                seed.SchedulableResources.Add(
                    new SchedulableResource
                    {
                        Id = resourceId,
                        TenantId = tenantId,
                        FacilityResourceProfileId = Guid.NewGuid(),
                        Name = "Synthetic first-use capacity race resource",
                    }
                );
                await seed.SaveChangesAsync();
            }

            var barrier = new TwoSaveBarrierInterceptor();
            await using var firstContext = CreateContext(
                connectionString,
                tenantId,
                actorId,
                barrier
            );
            await using var secondContext = CreateContext(
                connectionString,
                tenantId,
                actorId,
                barrier
            );
            async Task<ResourceCapacityBucket> GetOrCreateAndCommitAsync(
                PostgreSqlVenueDbContext context
            )
            {
                await using var transaction = await context.Database.BeginTransactionAsync();
                var bucket = await new ResourceCapacityBucketRepository(context).GetOrCreateAsync(
                    tenantId,
                    resourceId,
                    bucketStartUtc
                );
                await transaction.CommitAsync();
                return bucket;
            }

            var firstTask = GetOrCreateAndCommitAsync(firstContext);
            var secondTask = GetOrCreateAndCommitAsync(secondContext);

            var winners = await Task.WhenAll(firstTask, secondTask);

            Assert.Equal(winners[0].Id, winners[1].Id);
            Assert.All(winners, winner =>
            {
                Assert.Equal(tenantId, winner.TenantId);
                Assert.Equal(resourceId, winner.ResourceId);
                Assert.Equal(bucketStartUtc, winner.BucketStartUtc);
                Assert.Equal(0, winner.ConsumedQuantity);
                Assert.Equal(0, winner.Version);
            });

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.Single(
                await verification
                    .ResourceCapacityBuckets.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && row.ResourceId == resourceId
                        && row.BucketStartUtc == bucketStartUtc
                    )
                    .ToListAsync()
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .ResourceCapacityBuckets.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ResourceId == resourceId
                    && row.BucketStartUtc == bucketStartUtc
                )
                .ExecuteDeleteAsync();
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resourceId)
                .ExecuteDeleteAsync();
        }
    }

    [VenuePostgreSqlFact]
    public async Task Concurrent_first_use_holds_with_retry_strategy_commit_one_booking_and_one_capacity_allocation()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var reservationIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var idempotencyKeys = new[]
        {
            $"pg-first-hold-{Guid.NewGuid():N}",
            $"pg-first-hold-{Guid.NewGuid():N}",
        };
        var operationName = "ResourceSchedulingBooking.CreateHold";
        var interval = new TimeInterval(
            new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc)
        );

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (var seed = CreateContext(connectionString, tenantId, actorId))
            {
                seed.SchedulableResources.Add(
                    new SchedulableResource
                    {
                        Id = resourceId,
                        TenantId = tenantId,
                        FacilityResourceProfileId = Guid.NewGuid(),
                        Name = "Synthetic concurrent first-use hold resource",
                        Capacity = new CapacityPolicy { MaxConcurrentUsage = 1 },
                        PublicationStatus = PublicationStatus.Published,
                    }
                );

                foreach (var reservationId in reservationIds)
                {
                    seed.Reservations.Add(
                        new Reservation
                        {
                            Id = reservationId,
                            TenantId = tenantId,
                            ReservationNumber = $"R{Guid.NewGuid():N}"[..20],
                            ResourceId = resourceId,
                            RequestedStartUtc = interval.StartUtc,
                            RequestedEndUtc = interval.EndUtc,
                            Quantity = 1,
                            CustomerContactId = Guid.NewGuid(),
                            BookerContactId = Guid.NewGuid(),
                            PayerContactId = Guid.NewGuid(),
                        }
                    );
                }

                await seed.SaveChangesAsync();
            }

            var barrier = new TwoSaveBarrierInterceptor();
            await using var firstContext = CreateRetryContext(
                connectionString,
                tenantId,
                actorId,
                barrier
            );
            await using var secondContext = CreateRetryContext(
                connectionString,
                tenantId,
                actorId,
                barrier
            );
            var quota = Substitute.For<IQuotaCounterService>();
            quota
                .TryReserveSlotAsync(
                    tenantId,
                    QuotaResourceTypes.Reservation,
                    Arg.Any<CancellationToken>()
                )
                .Returns(true);
            var features = Substitute.For<IFeatureChecker>();
            features
                .GetLimitAsync(tenantId, "Venue.MaxActiveHolds", Arg.Any<CancellationToken>())
                .Returns(-1);
            var availability = Substitute.For<IAvailabilityProjectionResolver>();
            availability
                .ResolveAsync(resourceId, interval, Arg.Any<CancellationToken>())
                .Returns(Result.Success(new AvailabilityProjection(resourceId, [interval])));
            var localizer = Substitute.For<ILocalizer>();
            localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
            localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

            CreateHoldCommandHandler CreateHandler(
                PostgreSqlVenueDbContext context,
                Guid reservationId
            )
            {
                var currentUser = Substitute.For<ICurrentUser>();
                currentUser.TenantId.Returns(tenantId);
                currentUser.EffectiveTenantId.Returns(tenantId);
                currentUser.Id.Returns(actorId);
                currentUser.HasPermission("booking-holds.create").Returns(true);

                var ids = Substitute.For<IIdEncryptionService>();
                var reservationToken = reservationId.ToString("D");
                ids.TryDecrypt(reservationToken).Returns(reservationId);
                ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("D"));

                var reservations = new ReservationRepository(context);
                var allocator = new CapacityBucketAllocator(
                    reservations,
                    new ResourceCapacityBucketRepository(context),
                    localizer
                );

                return new CreateHoldCommandHandler(
                    reservations,
                    new BookingRequestRepository(context),
                    new BookingHoldRepository(context),
                    new BookingIdempotencyRecordRepository(context),
                    new BookingStatusHistoryRepository(context),
                    new CapacityLedgerEntryRepository(context),
                    new SchedulableResourceRepository(context),
                    availability,
                    allocator,
                    quota,
                    ids,
                    new VenueUnitOfWork(context),
                    localizer,
                    currentUser,
                    NullLogger<CreateHoldCommandHandler>.Instance,
                    VenueOperationalScopeGuardTestDouble.Allow(),
                    features
                );
            }

            var firstTask = CreateHandler(firstContext, reservationIds[0])
                .Handle(
                    new CreateHoldCommand(reservationIds[0].ToString("D"), idempotencyKeys[0]),
                    CancellationToken.None
                );
            var secondTask = CreateHandler(secondContext, reservationIds[1])
                .Handle(
                    new CreateHoldCommand(reservationIds[1].ToString("D"), idempotencyKeys[1]),
                    CancellationToken.None
                );
            var results = await Task.WhenAll(firstTask, secondTask);

            Assert.True(barrier.BothArrived);
            Assert.Single(results, result => result.IsSuccess);
            var rejected = Assert.Single(results, result => result.IsFailure);
            Assert.Equal(ErrorCodes.OperationConflict, rejected.Error.Code);

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.Single(
                await verification
                    .BookingHolds.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId && row.Status == BookingHoldStatus.Active
                    )
                    .ToListAsync()
            );
            Assert.Single(
                await verification
                    .Reservations.AsNoTracking()
                    .Where(row => row.TenantId == tenantId && row.Status == ReservationStatus.Held)
                    .ToListAsync()
            );
            Assert.Single(
                await verification
                    .BookingStatusHistories.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && reservationIds.Contains(row.ReservationId)
                        && row.TransitionCode == "T04"
                    )
                    .ToListAsync()
            );
            Assert.Equal(
                2,
                await verification
                    .CapacityLedgerEntries.AsNoTracking()
                    .CountAsync(row =>
                        row.TenantId == tenantId
                        && reservationIds.Contains(row.ReservationId)
                        && row.Reason == CapacityLedgerEntryReason.HoldCreated
                    )
            );
            var buckets = await verification
                .ResourceCapacityBuckets.AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                .ToListAsync();
            Assert.Equal(2, buckets.Count);
            Assert.All(buckets, bucket =>
            {
                Assert.Equal(1, bucket.ConsumedQuantity);
                Assert.Equal(1, bucket.Version);
            });
            Assert.Equal(
                2,
                await verification
                    .BookingIdempotencyRecords.AsNoTracking()
                    .CountAsync(row =>
                        row.TenantId == tenantId
                        && row.OperationName == operationName
                        && idempotencyKeys.Contains(row.Key)
                    )
            );
            await quota
                .Received(2)
                .TryReserveSlotAsync(
                    tenantId,
                    QuotaResourceTypes.Reservation,
                    Arg.Any<CancellationToken>()
                );
            await quota
                .Received(1)
                .ReleaseReservationAsync(
                    tenantId,
                    QuotaResourceTypes.Reservation,
                    Arg.Any<CancellationToken>()
                );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .CapacityLedgerEntries.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId && reservationIds.Contains(row.ReservationId)
                )
                .ExecuteDeleteAsync();
            await cleanup
                .BookingHolds.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId && reservationIds.Contains(row.ReservationId)
                )
                .ExecuteDeleteAsync();
            await cleanup
                .BookingIdempotencyRecords.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.OperationName == operationName
                    && idempotencyKeys.Contains(row.Key)
                )
                .ExecuteDeleteAsync();
            await cleanup
                .BookingStatusHistories.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId && reservationIds.Contains(row.ReservationId)
                )
                .ExecuteDeleteAsync();
            await cleanup
                .ResourceCapacityBuckets.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                .ExecuteDeleteAsync();
            await cleanup
                .Reservations.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && reservationIds.Contains(row.Id))
                .ExecuteDeleteAsync();
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resourceId)
                .ExecuteDeleteAsync();
        }
    }

    /// <summary>
    /// Exercises T06 through the production handler and PostgreSQL repositories, proving that the
    /// confirmation receipt and lifecycle effects commit once and survive a lost-response retry.
    /// </summary>
    [VenuePostgreSqlFact]
    public async Task Confirm_reservation_with_retry_strategy_persists_one_receipt_and_replays_without_repeating_effects()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var holdId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var changedQuoteId = Guid.NewGuid();
        var snapshotId = Guid.NewGuid();
        var key = $"pg-confirm-{Guid.NewGuid():N}";
        var nowUtc = new DateTime(2026, 10, 20, 8, 5, 0, DateTimeKind.Utc);
        var reservationToken = reservationId.ToString("D");
        var quoteToken = quoteId.ToString("D");
        var changedQuoteToken = changedQuoteId.ToString("D");
        const string operationName = "ResourceSchedulingBooking.ConfirmReservation";

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        var quotaCounter = Substitute.For<IQuotaCounterService>();
        var priceSnapshots = Substitute.For<IPriceSnapshotCaptureService>();
        priceSnapshots
            .CapturePendingAsync(
                Arg.Any<PriceSnapshotCaptureRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new PriceSnapshotCaptureResult(snapshotId, WasIdempotentReplay: false)
                )
            );
        priceSnapshots
            .MarkBoundAsync(
                tenantId,
                snapshotId,
                reservationId,
                actorId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        try
        {
            await using (var seed = CreateContext(connectionString, tenantId, actorId))
            {
                seed.SchedulableResources.Add(
                    new SchedulableResource
                    {
                        Id = resourceId,
                        TenantId = tenantId,
                        FacilityResourceProfileId = Guid.NewGuid(),
                        Name = "Synthetic PostgreSQL confirmation resource",
                        PublicationStatus = PublicationStatus.Published,
                    }
                );
                var reservation = new Reservation
                {
                    Id = reservationId,
                    TenantId = tenantId,
                    ReservationNumber = $"PG-{Guid.NewGuid():N}"[..20],
                    ResourceId = resourceId,
                    RequestedStartUtc = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc),
                    RequestedEndUtc = new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc),
                    Quantity = 1,
                    CustomerContactId = Guid.NewGuid(),
                    BookerContactId = Guid.NewGuid(),
                    PayerContactId = Guid.NewGuid(),
                };
                reservation.TransitionTo(ReservationStatus.Held);
                seed.Reservations.Add(reservation);
                seed.BookingHolds.Add(
                    new BookingHold
                    {
                        Id = holdId,
                        TenantId = tenantId,
                        ReservationId = reservationId,
                        IdempotencyKey = $"pg-hold-{Guid.NewGuid():N}",
                        Status = BookingHoldStatus.Active,
                        ExpiresAtUtc = nowUtc.AddMinutes(25),
                    }
                );
                await seed.SaveChangesAsync();
            }

            var command = new ConfirmReservationCommand(reservationToken, key, quoteToken);
            // Exercise independent request scopes concurrently so the provider-level hold CAS and
            // committed receipt recovery are tested under contention, not only sequential replay.
            var holdConversionBarrier = new HoldConversionCommandBarrier();
            await using (
                var concurrentContextA = CreateRetryContext(
                    connectionString,
                    tenantId,
                    actorId,
                    holdConversionBarrier
                )
            )
            await using (
                var concurrentContextB = CreateRetryContext(
                    connectionString,
                    tenantId,
                    actorId,
                    holdConversionBarrier
                )
            )
            {
                var concurrentResults = await Task.WhenAll(
                    CreateConfirmReservationHandler(
                            concurrentContextA,
                            tenantId,
                            actorId,
                            reservationId,
                            nowUtc,
                            quotaCounter,
                            priceSnapshots
                        )
                        .Handle(command, CancellationToken.None),
                    CreateConfirmReservationHandler(
                            concurrentContextB,
                            tenantId,
                            actorId,
                            reservationId,
                            nowUtc,
                            quotaCounter,
                            priceSnapshots
                        )
                        .Handle(command, CancellationToken.None)
                );

                Assert.Equal(2, holdConversionBarrier.ArrivalCount);
                Assert.All(concurrentResults, result =>
                {
                    Assert.True(result.IsSuccess);
                    Assert.Equal(reservationToken, result.Value.ReservationId);
                    Assert.Equal(holdId.ToString("D"), result.Value.BookingHoldId);
                });
            }

            // A new context models a retry after the first response was lost.
            await using (
                var replayContext = CreateRetryContext(connectionString, tenantId, actorId)
            )
            {
                var replayResult = await CreateConfirmReservationHandler(
                        replayContext,
                        tenantId,
                        actorId,
                        reservationId,
                        nowUtc,
                        quotaCounter,
                        priceSnapshots
                    )
                    .Handle(command, CancellationToken.None);
                Assert.True(replayResult.IsSuccess);
                Assert.Equal(reservationToken, replayResult.Value.ReservationId);

                var changedPayload = command with { PriceQuoteId = changedQuoteToken };
                var conflict = await CreateConfirmReservationHandler(
                        replayContext,
                        tenantId,
                        actorId,
                        reservationId,
                        nowUtc,
                        quotaCounter,
                        priceSnapshots
                    )
                    .Handle(changedPayload, CancellationToken.None);
                Assert.False(conflict.IsSuccess);
                Assert.Equal(ErrorCodes.OperationConflict, conflict.Error.Code);
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            var persistedReservation = await verification
                .Reservations.AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == reservationId);
            Assert.Equal(ReservationStatus.Confirmed, persistedReservation.Status);
            Assert.Equal(snapshotId, persistedReservation.PriceSnapshotId);

            var persistedHold = await verification
                .BookingHolds.AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == holdId);
            Assert.Equal(BookingHoldStatus.Converted, persistedHold.Status);

            Assert.Single(
                await verification
                    .BookingIdempotencyRecords.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && row.OperationName == operationName
                        && row.Key == key
                    )
                    .ToListAsync()
            );
            Assert.Single(
                await verification
                    .BookingStatusHistories.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && row.ReservationId == reservationId
                        && row.TransitionCode == "T06"
                    )
                    .ToListAsync()
            );
            var conversionLedger = await verification
                .CapacityLedgerEntries.AsNoTracking()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ReservationId == reservationId
                    && row.Reason == CapacityLedgerEntryReason.HoldConverted
                )
                .ToListAsync();
            var ledgerEntry = Assert.Single(conversionLedger);
            Assert.Equal(0, ledgerEntry.DeltaQuantity);

            var handoffMessages = await verification
                .OutboxMessages.AsNoTracking()
                .Where(row =>
                    row.Type
                    == typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            Assert.Single(handoffMessages, row =>
                row.Content.Contains(reservationId.ToString("D"))
            );
            await quotaCounter
                .Received(1)
                .ConfirmReservationAsync(
                    tenantId,
                    QuotaResourceTypes.Reservation,
                    Arg.Any<CancellationToken>()
                );
            await priceSnapshots
                .Received(1)
                .CapturePendingAsync(
                    Arg.Is<PriceSnapshotCaptureRequest>(request =>
                        request.ReservationId == reservationId && request.PriceQuoteId == quoteId
                    ),
                    Arg.Any<CancellationToken>()
                );
            await priceSnapshots
                .Received(1)
                .MarkBoundAsync(
                    tenantId,
                    snapshotId,
                    reservationId,
                    actorId,
                    Arg.Any<CancellationToken>()
                );

            await ExerciseConcurrentConfirmPayloadConflictAsync(
                (cs, tenant, actor, interceptors) =>
                    CreateRetryContext(cs, tenant, actor, interceptors),
                connectionString,
                tenantId,
                actorId,
                nowUtc,
                "pg"
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            var handoffMessages = await cleanup
                .OutboxMessages.AsNoTracking()
                .Where(row =>
                    row.Type
                    == typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            var handoffIds = handoffMessages
                .Where(row => row.Content.Contains(reservationId.ToString("D")))
                .Select(row => row.Id)
                .ToArray();
            if (handoffIds.Length > 0)
            {
                await cleanup
                    .OutboxMessages.Where(row => handoffIds.Contains(row.Id))
                    .ExecuteDeleteAsync();
            }

            await cleanup
                .BookingIdempotencyRecords.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId && row.OperationName == operationName && row.Key == key
                )
                .ExecuteDeleteAsync();
            await cleanup
                .CapacityLedgerEntries.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .BookingStatusHistories.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .BookingHolds.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == holdId)
                .ExecuteDeleteAsync();
            await cleanup
                .Reservations.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resourceId)
                .ExecuteDeleteAsync();
        }
    }

    private static async Task<Core.Application.Common.Result<string>> ExecuteDraftAsync(
        string connectionString,
        Guid tenantId,
        Guid actorId,
        Guid resourceId,
        Guid contactId,
        CreateBookingDraftCommand command,
        IInterceptor? interceptor = null
    )
    {
        await using var context = CreateContext(
            connectionString,
            tenantId,
            actorId,
            interceptor is null ? [] : [interceptor]
        );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        currentUser.HasPermission("reservations.create").Returns(true);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("encrypted-resource").Returns(resourceId);
        ids.TryDecrypt("encrypted-contact").Returns(contactId);
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("D"));

        var contactReader = Substitute.For<IContactReader>();
        contactReader
            .GetByIdAsync(tenantId, contactId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new ContactSummary(contactId, tenantId, "Synthetic customer")));

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

        var handler = new CreateBookingDraftCommandHandler(
            new ReservationRepository(context),
            new SchedulableResourceRepository(context),
            new BookingStatusHistoryRepository(context),
            contactReader,
            ids,
            new VenueUnitOfWork(context),
            localizer,
            currentUser,
            VenueOperationalScopeGuardTestDouble.Allow(),
            featureChecker,
            new BookingIdempotencyRecordRepository(context)
        );

        return await handler.Handle(command, CancellationToken.None);
    }

    internal static ConfirmReservationCommandHandler CreateConfirmReservationHandler(
        VenueDbContext context,
        Guid tenantId,
        Guid actorId,
        Guid reservationId,
        DateTime nowUtc,
        IQuotaCounterService quotaCounter,
        IPriceSnapshotCaptureService priceSnapshots
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        currentUser.HasPermission("reservations.confirm").Returns(true);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt(Arg.Any<string>())
            .Returns(call => Guid.TryParse(call.Arg<string>(), out var id) ? id : null);
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("D"));

        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(nowUtc);
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

        return new ConfirmReservationCommandHandler(
            new ReservationRepository(context),
            new BookingHoldRepository(context),
            new BookingIdempotencyRecordRepository(context),
            new BookingStatusHistoryRepository(context),
            new CapacityLedgerEntryRepository(context),
            quotaCounter,
            ids,
            new VenueUnitOfWork(context),
            localizer,
            currentUser,
            clock,
            NullLogger<ConfirmReservationCommandHandler>.Instance,
            new SchedulableResourceRepository(context),
            VenueOperationalScopeGuardTestDouble.Allow(),
            priceSnapshots
        );
    }

    internal static async Task ExerciseConcurrentConfirmPayloadConflictAsync(
        Func<string, Guid, Guid, IInterceptor[], VenueDbContext> createContext,
        string connectionString,
        Guid tenantId,
        Guid actorId,
        DateTime nowUtc,
        string providerTag
    )
    {
        var resourceId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var holdId = Guid.NewGuid();
        var quoteA = Guid.NewGuid();
        var quoteB = Guid.NewGuid();
        var snapshotId = Guid.NewGuid();
        var key = $"{providerTag}-t06-payload-race-{Guid.NewGuid():N}";
        var reservationToken = reservationId.ToString("D");
        var holdToken = holdId.ToString("D");
        const string operationName = "ResourceSchedulingBooking.ConfirmReservation";

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        var priceSnapshots = Substitute.For<IPriceSnapshotCaptureService>();
        priceSnapshots
            .CapturePendingAsync(
                Arg.Any<PriceSnapshotCaptureRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new PriceSnapshotCaptureResult(snapshotId, WasIdempotentReplay: false)
                )
            );
        priceSnapshots
            .MarkBoundAsync(
                tenantId,
                snapshotId,
                reservationId,
                actorId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        try
        {
            await using (var migration = createContext(connectionString, tenantId, actorId, []))
                await migration.Database.MigrateAsync();

            await using (var seed = createContext(connectionString, tenantId, actorId, []))
            {
                seed.SchedulableResources.Add(
                    new SchedulableResource
                    {
                        Id = resourceId,
                        TenantId = tenantId,
                        FacilityResourceProfileId = Guid.NewGuid(),
                        Name = $"Synthetic {providerTag} T06 payload race resource",
                        PublicationStatus = PublicationStatus.Published,
                    }
                );
                var reservation = new Reservation
                {
                    Id = reservationId,
                    TenantId = tenantId,
                    ReservationNumber = $"R{Guid.NewGuid():N}"[..20],
                    ResourceId = resourceId,
                    RequestedStartUtc = new DateTime(2026, 10, 20, 11, 0, 0, DateTimeKind.Utc),
                    RequestedEndUtc = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc),
                    Quantity = 1,
                    CustomerContactId = Guid.NewGuid(),
                    BookerContactId = Guid.NewGuid(),
                    PayerContactId = Guid.NewGuid(),
                };
                reservation.TransitionTo(ReservationStatus.Held);
                seed.Reservations.Add(reservation);
                seed.BookingHolds.Add(
                    new BookingHold
                    {
                        Id = holdId,
                        TenantId = tenantId,
                        ReservationId = reservationId,
                        IdempotencyKey = $"{providerTag}-t06-hold-{Guid.NewGuid():N}",
                        Status = BookingHoldStatus.Active,
                        ExpiresAtUtc = nowUtc.AddMinutes(25),
                    }
                );
                await seed.SaveChangesAsync();
            }

            var commandA = new ConfirmReservationCommand(
                reservationToken,
                key,
                quoteA.ToString("D")
            );
            var commandB = new ConfirmReservationCommand(
                reservationToken,
                key,
                quoteB.ToString("D")
            );
            var barrier = new HoldConversionCommandBarrier();
            await using (
                var contextA = createContext(connectionString, tenantId, actorId, [barrier])
            )
            await using (
                var contextB = createContext(connectionString, tenantId, actorId, [barrier])
            )
            {
                var resultA = CreateConfirmReservationHandler(
                        contextA,
                        tenantId,
                        actorId,
                        reservationId,
                        nowUtc,
                        quotaCounter,
                        priceSnapshots
                    )
                    .Handle(commandA, CancellationToken.None);
                var resultB = CreateConfirmReservationHandler(
                        contextB,
                        tenantId,
                        actorId,
                        reservationId,
                        nowUtc,
                        quotaCounter,
                        priceSnapshots
                    )
                    .Handle(commandB, CancellationToken.None);
                var results = await Task.WhenAll(resultA, resultB);

                Assert.Equal(2, barrier.ArrivalCount);
                Assert.Single(results, result => result.IsSuccess);
                var conflict = Assert.Single(results, result => !result.IsSuccess);
                Assert.Equal(ErrorCodes.OperationConflict, conflict.Error.Code);
                var winnerCommand = results[0].IsSuccess ? commandA : commandB;
                var winnerQuote = Guid.Parse(winnerCommand.PriceQuoteId);

                await using var replayContext = createContext(
                    connectionString,
                    tenantId,
                    actorId,
                    []
                );
                var replay = await CreateConfirmReservationHandler(
                        replayContext,
                        tenantId,
                        actorId,
                        reservationId,
                        nowUtc,
                        quotaCounter,
                        priceSnapshots
                    )
                    .Handle(winnerCommand, CancellationToken.None);
                Assert.True(replay.IsSuccess);
                Assert.Equal(reservationToken, replay.Value.ReservationId);
                Assert.Equal(holdToken, replay.Value.BookingHoldId);

                var losingCommand = results[0].IsSuccess ? commandB : commandA;
                var losingReplay = await CreateConfirmReservationHandler(
                        replayContext,
                        tenantId,
                        actorId,
                        reservationId,
                        nowUtc,
                        quotaCounter,
                        priceSnapshots
                    )
                    .Handle(losingCommand, CancellationToken.None);
                Assert.False(losingReplay.IsSuccess);
                Assert.Equal(ErrorCodes.OperationConflict, losingReplay.Error.Code);

                await using var verification = createContext(
                    connectionString,
                    tenantId,
                    actorId,
                    []
                );
                var persistedReservation = await verification
                    .Reservations.AsNoTracking()
                    .SingleAsync(row => row.TenantId == tenantId && row.Id == reservationId);
                Assert.Equal(ReservationStatus.Confirmed, persistedReservation.Status);
                Assert.Equal(snapshotId, persistedReservation.PriceSnapshotId);
                Assert.Equal(
                    BookingHoldStatus.Converted,
                    await verification
                        .BookingHolds.AsNoTracking()
                        .Where(row => row.TenantId == tenantId && row.Id == holdId)
                        .Select(row => row.Status)
                        .SingleAsync()
                );
                Assert.Single(
                    await verification
                        .BookingIdempotencyRecords.AsNoTracking()
                        .Where(row =>
                            row.TenantId == tenantId
                            && row.OperationName == operationName
                            && row.Key == key
                        )
                        .ToListAsync()
                );
                Assert.Single(
                    await verification
                        .BookingStatusHistories.AsNoTracking()
                        .Where(row =>
                            row.TenantId == tenantId
                            && row.ReservationId == reservationId
                            && row.TransitionCode == "T06"
                        )
                        .ToListAsync()
                );
                Assert.Single(
                    await verification
                        .CapacityLedgerEntries.AsNoTracking()
                        .Where(row =>
                            row.TenantId == tenantId
                            && row.ReservationId == reservationId
                            && row.Reason == CapacityLedgerEntryReason.HoldConverted
                        )
                        .ToListAsync()
                );
                var outboxMessages = await verification
                    .OutboxMessages.AsNoTracking()
                    .Where(row =>
                        row.Type
                        == typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName
                    )
                    .ToListAsync();
                Assert.Single(outboxMessages, row =>
                    row.Content.Contains(reservationId.ToString("D"))
                );

                await quotaCounter
                    .Received(1)
                    .ConfirmReservationAsync(
                        tenantId,
                        QuotaResourceTypes.Reservation,
                        Arg.Any<CancellationToken>()
                    );
                await priceSnapshots
                    .Received(1)
                    .CapturePendingAsync(
                        Arg.Is<PriceSnapshotCaptureRequest>(request =>
                            request.ReservationId == reservationId
                            && request.PriceQuoteId == winnerQuote
                        ),
                        Arg.Any<CancellationToken>()
                    );
                await priceSnapshots
                    .Received(1)
                    .MarkBoundAsync(
                        tenantId,
                        snapshotId,
                        reservationId,
                        actorId,
                        Arg.Any<CancellationToken>()
                    );
            }
        }
        finally
        {
            await using var cleanup = createContext(connectionString, tenantId, actorId, []);
            var messages = await cleanup
                .OutboxMessages.AsNoTracking()
                .Where(row =>
                    row.Type
                    == typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            var messageIds = messages
                .Where(row => row.Content.Contains(reservationId.ToString("D")))
                .Select(row => row.Id)
                .ToArray();
            if (messageIds.Length > 0)
                await cleanup
                    .OutboxMessages.Where(row => messageIds.Contains(row.Id))
                    .ExecuteDeleteAsync();

            await cleanup
                .BookingIdempotencyRecords.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId && row.OperationName == operationName && row.Key == key
                )
                .ExecuteDeleteAsync();
            await cleanup
                .CapacityLedgerEntries.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .BookingStatusHistories.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .BookingHolds.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == holdId)
                .ExecuteDeleteAsync();
            await cleanup
                .Reservations.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resourceId)
                .ExecuteDeleteAsync();
        }
    }

    private static async Task RemoveDraftRowsAsync(
        string connectionString,
        Guid tenantId,
        Guid resourceId,
        string key
    )
    {
        await using var context = CreateContext(connectionString, tenantId, Guid.NewGuid());
        var reservationIds = await context
            .Reservations.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
            .Select(row => row.Id)
            .ToListAsync();
        await context
            .BookingIdempotencyRecords.IgnoreQueryFilters()
            .Where(row =>
                row.TenantId == tenantId
                && row.OperationName == "ResourceSchedulingBooking.CreateBookingDraft"
                && row.Key == key
            )
            .ExecuteDeleteAsync();
        await context
            .BookingStatusHistories.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && reservationIds.Contains(row.ReservationId))
            .ExecuteDeleteAsync();
        await context
            .Reservations.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && reservationIds.Contains(row.Id))
            .ExecuteDeleteAsync();
        await context
            .SchedulableResources.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == resourceId)
            .ExecuteDeleteAsync();
    }

    private sealed class TwoSaveBarrierInterceptor : SaveChangesInterceptor
    {
        private int _arrivals;
        private readonly TaskCompletionSource _bothArrived = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        public bool BothArrived => _bothArrived.Task.IsCompletedSuccessfully;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (Interlocked.Increment(ref _arrivals) == 2)
                _bothArrived.TrySetResult();

            await _bothArrived.Task.WaitAsync(cancellationToken);
            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [VenuePostgreSqlFact]
    public async Task CheckIn_commits_status_history_and_receipt_once_and_rolls_back_post_CAS_failure()
    {
        var connectionString = RequireApprovedConnection();
        await using (
            var migrationContext = CreateContext(connectionString, Guid.NewGuid(), Guid.NewGuid())
        )
            await migrationContext.Database.MigrateAsync();

        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var (resourceId, reservationId) = await SeedConfirmedReservationAsync(
            connectionString,
            tenantId
        );
        var key = $"pg-check-in-{Guid.NewGuid():N}";

        try
        {
            await using (var context = CreateContext(connectionString, tenantId, actorId))
            {
                var handler = CreateCheckInHandler(context, tenantId, actorId, reservationId);
                var command = new CheckInReservationCommand(EncryptedReservationId, key);
                Assert.True((await handler.Handle(command, CancellationToken.None)).IsSuccess);
                Assert.True((await handler.Handle(command, CancellationToken.None)).IsSuccess);
            }

            await using (var verification = CreateContext(connectionString, tenantId, actorId))
            {
                var reservation = await verification
                    .Reservations.AsNoTracking()
                    .SingleAsync(row => row.Id == reservationId);
                Assert.Equal(ReservationStatus.CheckedIn, reservation.Status);
                Assert.Single(
                    await verification
                        .BookingStatusHistories.AsNoTracking()
                        .Where(row =>
                            row.ReservationId == reservationId && row.TransitionCode == "T09"
                        )
                        .ToListAsync()
                );
                Assert.Single(
                    await verification
                        .BookingIdempotencyRecords.AsNoTracking()
                        .Where(row =>
                            row.TenantId == tenantId
                            && row.OperationName == "ResourceSchedulingBooking.CheckInReservation"
                            && row.Key == key
                        )
                        .ToListAsync()
                );
            }

            var rollbackTenantId = Guid.NewGuid();
            var rollbackActorId = Guid.NewGuid();
            var (rollbackResourceId, rollbackReservationId) = await SeedConfirmedReservationAsync(
                connectionString,
                rollbackTenantId
            );
            try
            {
                await using (
                    var context = CreateContext(connectionString, rollbackTenantId, rollbackActorId)
                )
                {
                    var failingHistory = Substitute.For<IBookingStatusHistoryRepository>();
                    failingHistory
                        .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>())
                        .ThrowsAsync(new InvalidOperationException("synthetic history failure"));
                    var handler = CreateCheckInHandler(
                        context,
                        rollbackTenantId,
                        rollbackActorId,
                        rollbackReservationId,
                        failingHistory
                    );

                    await Assert.ThrowsAsync<InvalidOperationException>(() =>
                        handler.Handle(
                            new CheckInReservationCommand(
                                EncryptedReservationId,
                                $"pg-rollback-{Guid.NewGuid():N}"
                            ),
                            CancellationToken.None
                        )
                    );
                }

                await using var verification = CreateContext(
                    connectionString,
                    rollbackTenantId,
                    rollbackActorId
                );
                var reservation = await verification
                    .Reservations.AsNoTracking()
                    .SingleAsync(row => row.Id == rollbackReservationId);
                Assert.Equal(ReservationStatus.Confirmed, reservation.Status);
                Assert.Empty(
                    await verification
                        .BookingStatusHistories.AsNoTracking()
                        .Where(row => row.ReservationId == rollbackReservationId)
                        .ToListAsync()
                );
                Assert.Empty(
                    await verification
                        .BookingIdempotencyRecords.IgnoreQueryFilters()
                        .AsNoTracking()
                        .Where(row => row.TenantId == rollbackTenantId)
                        .ToListAsync()
                );
            }
            finally
            {
                await RemoveSyntheticRowsAsync(
                    connectionString,
                    rollbackTenantId,
                    rollbackResourceId,
                    rollbackReservationId
                );
            }
        }
        finally
        {
            await RemoveSyntheticRowsAsync(connectionString, tenantId, resourceId, reservationId);
        }
    }

    [VenuePostgreSqlFact]
    public async Task No_show_receipt_replays_same_reason_and_conflicts_on_changed_reason()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var (resourceId, reservationId) = await SeedConfirmedReservationAsync(
            connectionString,
            tenantId
        );
        var operationName = "ResourceSchedulingBooking.MarkReservationNoShow";
        var idempotencyKey = $"pg-no-show-{Guid.NewGuid():N}";
        var slotStart = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc);

        try
        {
            await using (var seed = CreateContext(connectionString, tenantId, actorId))
            {
                foreach (var bucketStartUtc in new[] { slotStart, slotStart.AddMinutes(30) })
                {
                    seed.ResourceCapacityBuckets.Add(
                        new ResourceCapacityBucket
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ResourceId = resourceId,
                            BucketStartUtc = bucketStartUtc,
                            ConsumedQuantity = 1,
                            Version = 0,
                            UpdatedAtUtc = slotStart,
                        }
                    );
                    seed.CapacityLedgerEntries.Add(
                        new CapacityLedgerEntry
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ResourceId = resourceId,
                            ReservationId = reservationId,
                            BucketStartUtc = bucketStartUtc,
                            DeltaQuantity = 1,
                            Reason = CapacityLedgerEntryReason.HoldCreated,
                        }
                    );
                }

                await seed.SaveChangesAsync();
            }

            var race = await RunConcurrentNoShowAsync(
                interceptors => CreateContext(connectionString, tenantId, actorId, interceptors),
                tenantId,
                actorId,
                reservationId,
                idempotencyKey,
                "Customer did not arrive",
                "Facility closure"
            );
            Assert.Single(race, result => result.IsSuccess);
            var conflictResult = Assert.Single(race, result => result.IsFailure);
            Assert.Equal(ErrorCodes.OperationConflict, conflictResult.Error.Code);

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            var reservation = await verification
                .Reservations.AsNoTracking()
                .SingleAsync(row => row.Id == reservationId);
            Assert.Equal(ReservationStatus.NoShow, reservation.Status);
            var history = await verification
                .BookingStatusHistories.AsNoTracking()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ReservationId == reservationId
                    && row.TransitionCode == "T12"
                )
                .ToListAsync();
            var historyRow = Assert.Single(history);
            Assert.Contains(
                historyRow.Reason,
                new[] { "Customer did not arrive", "Facility closure" }
            );
            Assert.Single(
                await verification
                    .BookingIdempotencyRecords.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && row.OperationName == operationName
                        && row.Key == idempotencyKey
                    )
                    .ToListAsync()
            );
            var buckets = await verification
                .ResourceCapacityBuckets.AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                .ToListAsync();
            Assert.Equal(2, buckets.Count);
            Assert.All(buckets, bucket =>
            {
                Assert.Equal(0, bucket.ConsumedQuantity);
                Assert.Equal(1, bucket.Version);
            });
            var releaseEntries = await verification
                .CapacityLedgerEntries.AsNoTracking()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ReservationId == reservationId
                    && row.Reason == CapacityLedgerEntryReason.ReservationMarkedNoShow
                )
                .ToListAsync();
            Assert.Equal(2, releaseEntries.Count);
            Assert.All(releaseEntries, entry => Assert.Equal(-1, entry.DeltaQuantity));

            await using (var replayContext = CreateContext(connectionString, tenantId, actorId))
            {
                var handler = CreateMarkNoShowHandler(
                    replayContext,
                    tenantId,
                    actorId,
                    reservationId
                );
                Assert.True(
                    (
                        await handler.Handle(
                            new MarkReservationNoShowCommand(
                                EncryptedReservationId,
                                idempotencyKey,
                                $"  {historyRow.Reason}  "
                            ),
                            CancellationToken.None
                        )
                    ).IsSuccess
                );
                var losingPayload =
                    historyRow.Reason == "Customer did not arrive"
                        ? "Facility closure"
                        : "Customer did not arrive";
                var changedRetry = await handler.Handle(
                    new MarkReservationNoShowCommand(
                        EncryptedReservationId,
                        idempotencyKey,
                        losingPayload
                    ),
                    CancellationToken.None
                );
                Assert.False(changedRetry.IsSuccess);
                Assert.Equal(ErrorCodes.OperationConflict, changedRetry.Error.Code);
            }
        }
        finally
        {
            await RemoveNoShowRowsAsync(
                connectionString,
                tenantId,
                resourceId,
                reservationId,
                idempotencyKey
            );
        }
    }

    [VenuePostgreSqlFact]
    public Task Confirmed_cancellation_receipt_replays_reason_and_conflicts_on_change()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        return ExerciseConfirmedCancellationAcceptanceAsync(
            () => CreateContext(connectionString, tenantId, actorId),
            tenantId,
            actorId,
            "pg"
        );
    }

    [VenuePostgreSqlFact]
    public Task Held_cancellation_repairs_failed_quota_release_from_committed_source_state()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        return ExerciseConfirmedCancellationAcceptanceAsync(
            () => CreateContext(connectionString, tenantId, actorId),
            tenantId,
            actorId,
            "pg-held",
            withActiveHold: true
        );
    }

    [VenuePostgreSqlFact]
    public async Task Failed_save_retry_coalesces_audit_to_the_latest_successful_snapshot()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await EnsureOutboxTablesAsync(connectionString, tenantId, actorId);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var failOnceInterceptor = new FailOnceBeforeSaveInterceptor();
        var resourceId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = resourceId,
            TenantId = tenantId,
            FacilityResourceProfileId = Guid.NewGuid(),
            Name = "synthetic initial value",
        };
        var failedAttemptEventId = Guid.Empty;

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    failOnceInterceptor
                )
            )
            {
                context.SchedulableResources.Add(resource);
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    context.SaveChangesAsync()
                );
                Assert.Empty(await AuditMessagesForEntity(context, resourceId).ToListAsync());
                var failedAttemptMessage = Assert.Single(context.OutboxMessages.Local);
                var failedAttemptEvent =
                    JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                        failedAttemptMessage.Content,
                        OutboxJsonOptions
                    );
                Assert.NotNull(failedAttemptEvent);
                failedAttemptEventId = failedAttemptEvent.EventId;

                resource.Name = "synthetic retry final value";
                await context.SaveChangesAsync();
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.Equal(
                "synthetic retry final value",
                (
                    await verification
                        .SchedulableResources.AsNoTracking()
                        .SingleAsync(row => row.Id == resourceId)
                ).Name
            );
            var message = await AuditMessagesForEntity(verification, resourceId).SingleAsync();
            var auditEvent = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                message.Content,
                OutboxJsonOptions
            );
            Assert.NotNull(auditEvent);
            Assert.Equal(failedAttemptEventId, message.Id);
            Assert.Equal(message.Id, auditEvent.EventId);
            Assert.Equal(AuditEventTypes.Create, auditEvent.AuditLog.EventType);
            Assert.Equal(resourceId.ToString(), auditEvent.AuditLog.EntityId);
            Assert.Contains(
                "synthetic retry final value",
                auditEvent.AuditLog.NewValues,
                StringComparison.Ordinal
            );
            Assert.DoesNotContain(
                "synthetic initial value",
                auditEvent.AuditLog.NewValues,
                StringComparison.Ordinal
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resourceId)
                .ExecuteDeleteAsync();
            await CleanupAuditOutboxAsync(cleanup, resourceId);
        }
    }

    [VenuePostgreSqlFact]
    public async Task Failed_save_retry_after_explicit_transaction_commit_persists_one_audit_event()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var committedResource = NewResource(tenantId);
        var retriedResource = NewResource(tenantId);
        retriedResource.Name = "synthetic explicit transaction retry";

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await EnsureOutboxTablesAsync(connectionString, tenantId, actorId);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var failRetryOnce = new FailNamedResourceOnceInterceptor(retriedResource.Name);
        var pendingEventId = Guid.Empty;

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor,
                    failRetryOnce
                )
            )
            {
                await using (var transaction = await context.Database.BeginTransactionAsync())
                {
                    context.SchedulableResources.Add(committedResource);
                    await context.SaveChangesAsync();

                    context.SchedulableResources.Add(retriedResource);
                    await Assert.ThrowsAsync<InvalidOperationException>(() =>
                        context.SaveChangesAsync()
                    );
                    pendingEventId = context
                        .Set<OutboxMessage>()
                        .Local.Single(message =>
                            message.Content.Contains(
                                retriedResource.Id.ToString(),
                                StringComparison.Ordinal
                            )
                        )
                        .Id;

                    await transaction.CommitAsync();
                }

                // A later successful SaveChanges on the same context retries the failed entity.
                await context.SaveChangesAsync();
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.True(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == committedResource.Id)
            );
            Assert.True(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == retriedResource.Id)
            );

            var messages = await verification
                .OutboxMessages.AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                    && (
                        message.Content.Contains($"\"entityId\":\"{committedResource.Id:D}\"")
                        || message.Content.Contains($"\"entityId\":\"{retriedResource.Id:D}\"")
                    )
                )
                .ToListAsync();
            Assert.Equal(2, messages.Count);
            var payloads = messages
                .Select(message =>
                    JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                        message.Content,
                        OutboxJsonOptions
                    )
                )
                .Where(auditEvent => auditEvent is not null)
                .Cast<EntityChangeAuditCommittedEvent>()
                .ToArray();
            Assert.Single(payloads, auditEvent =>
                auditEvent.AuditLog.EntityId == committedResource.Id.ToString()
            );
            var retryEvent = Assert.Single(payloads, auditEvent =>
                auditEvent.AuditLog.EntityId == retriedResource.Id.ToString()
            );
            Assert.Equal(pendingEventId, retryEvent.EventId);
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId
                    && (row.Id == committedResource.Id || row.Id == retriedResource.Id)
                )
                .ExecuteDeleteAsync();
            await CleanupAuditOutboxAsync(cleanup, committedResource.Id, retriedResource.Id);
        }
    }

    [VenuePostgreSqlFact]
    public async Task Audit_waits_for_explicit_transaction_commit_and_is_discarded_on_rollback()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await EnsureOutboxTablesAsync(connectionString, tenantId, actorId);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var committedResource = NewResource(tenantId);
        var rolledBackResource = NewResource(tenantId);

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            {
                await using (var transaction = await context.Database.BeginTransactionAsync())
                {
                    context.SchedulableResources.Add(committedResource);
                    await context.SaveChangesAsync();
                    Assert.Single(
                        await AuditMessagesForEntity(context, committedResource.Id).ToListAsync()
                    );

                    committedResource.Name = "Synthetic transaction audit committed update";
                    await context.SaveChangesAsync();
                    Assert.Equal(
                        2,
                        await AuditMessagesForEntity(context, committedResource.Id).CountAsync()
                    );

                    await transaction.CommitAsync();
                }

                await using (var transaction = await context.Database.BeginTransactionAsync())
                {
                    context.SchedulableResources.Add(rolledBackResource);
                    await context.SaveChangesAsync();
                    await transaction.RollbackAsync();
                }
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.True(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == committedResource.Id)
            );
            Assert.False(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == rolledBackResource.Id)
            );
            var committedAuditMessages = await AuditMessagesForEntity(
                    verification,
                    committedResource.Id
                )
                .ToListAsync();
            Assert.Empty(
                await AuditMessagesForEntity(verification, rolledBackResource.Id).ToListAsync()
            );
            Assert.Equal(2, committedAuditMessages.Count);
            var auditPayloads = committedAuditMessages
                .Select(message =>
                    JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                        message.Content,
                        OutboxJsonOptions
                    )
                )
                .Where(auditEvent => auditEvent is not null)
                .Cast<EntityChangeAuditCommittedEvent>()
                .Select(auditEvent => auditEvent.AuditLog)
                .ToArray();
            Assert.Contains(auditPayloads, audit =>
                audit.EventType == AuditEventTypes.Create
                && audit.EntityId == committedResource.Id.ToString()
            );
            Assert.Contains(auditPayloads, audit =>
                audit.EventType == AuditEventTypes.Update
                && audit.EntityId == committedResource.Id.ToString()
                && audit.NewValues!.Contains(
                    "Synthetic transaction audit committed update",
                    StringComparison.Ordinal
                )
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId
                    && (row.Id == committedResource.Id || row.Id == rolledBackResource.Id)
                )
                .ExecuteDeleteAsync();
            await CleanupAuditOutboxAsync(cleanup, committedResource.Id, rolledBackResource.Id);
        }
    }

    [VenuePostgreSqlFact]
    public async Task Unit_of_work_rollback_completes_after_request_cancellation_and_discards_audit()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resource = NewResource(tenantId);
        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await EnsureOutboxTablesAsync(connectionString, tenantId, actorId);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            {
                using var unitOfWork = new UnitOfWork(context);
                await unitOfWork.BeginTransactionAsync();
                context.SchedulableResources.Add(resource);
                await unitOfWork.SaveChangesAsync();
                Assert.Single(context.OutboxMessages.Local);

                using var cancellation = new CancellationTokenSource();
                cancellation.Cancel();
                await unitOfWork.RollbackTransactionAsync(cancellation.Token);

                // The production transaction interceptor must observe rollback and detach the
                // outbox row that would otherwise remain tracked after request cancellation.
                Assert.Empty(context.OutboxMessages.Local);
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.False(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == resource.Id)
            );
            Assert.Empty(
                await verification
                    .OutboxMessages.AsNoTracking()
                    .Where(message =>
                        message.Type
                            == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                        && message.Content.Contains(resource.Id.ToString())
                    )
                    .ToListAsync()
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resource.Id)
                .ExecuteDeleteAsync();
            await CleanupAuditOutboxAsync(cleanup, resource.Id);
        }
    }

    [VenuePostgreSqlFact]
    public async Task Unit_of_work_commit_rolls_back_and_discards_audit_after_request_cancellation()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resource = NewResource(tenantId);
        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await EnsureOutboxTablesAsync(connectionString, tenantId, actorId);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            {
                using var unitOfWork = new UnitOfWork(context);
                await unitOfWork.BeginTransactionAsync();
                context.SchedulableResources.Add(resource);
                await unitOfWork.SaveChangesAsync();
                Assert.Single(context.OutboxMessages.Local);

                using var cancellation = new CancellationTokenSource();
                cancellation.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    unitOfWork.CommitTransactionAsync(cancellation.Token)
                );

                Assert.Empty(context.OutboxMessages.Local);
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.False(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == resource.Id)
            );
            Assert.Empty(
                await verification
                    .OutboxMessages.AsNoTracking()
                    .Where(message =>
                        message.Type
                            == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                        && message.Content.Contains(resource.Id.ToString())
                    )
                    .ToListAsync()
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resource.Id)
                .ExecuteDeleteAsync();
            await CleanupAuditOutboxAsync(cleanup, resource.Id);
        }
    }

    [VenuePostgreSqlFact]
    public async Task Unit_of_work_execution_strategy_rolls_back_and_discards_audit_after_cancellation()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resource = NewResource(tenantId);
        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await EnsureOutboxTablesAsync(connectionString, tenantId, actorId);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            {
                using var unitOfWork = new UnitOfWork(context);
                using var cancellation = new CancellationTokenSource();

                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    unitOfWork.ExecuteInTransactionAsync(
                        async token =>
                        {
                            context.SchedulableResources.Add(resource);
                            await unitOfWork.SaveChangesAsync(token);
                            Assert.Single(context.OutboxMessages.Local);
                            cancellation.Cancel();
                            throw new OperationCanceledException(cancellation.Token);
                        },
                        cancellation.Token
                    )
                );

                Assert.Empty(context.OutboxMessages.Local);
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.False(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == resource.Id)
            );
            Assert.Empty(
                await verification
                    .OutboxMessages.AsNoTracking()
                    .Where(message =>
                        message.Type
                            == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                        && message.Content.Contains(resource.Id.ToString())
                    )
                    .ToListAsync()
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resource.Id)
                .ExecuteDeleteAsync();
            await CleanupAuditOutboxAsync(cleanup, resource.Id);
        }
    }

    private static async Task CleanupAuditOutboxAsync(
        VenueDbContext context,
        params Guid[] entityIds
    )
    {
        var entityIdSet = entityIds.Select(id => id.ToString()).ToHashSet(StringComparer.Ordinal);
        var candidates = await context
            .OutboxMessages.AsNoTracking()
            .Where(message =>
                message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
            )
            .ToListAsync();
        var messageIds = candidates
            .Where(message =>
            {
                var auditEvent = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                    message.Content,
                    OutboxJsonOptions
                );
                return auditEvent is not null
                    && entityIdSet.Contains(auditEvent.AuditLog.EntityId ?? string.Empty);
            })
            .Select(message => message.Id)
            .ToArray();

        if (messageIds.Length > 0)
        {
            await context
                .OutboxMessages.Where(message => messageIds.Contains(message.Id))
                .ExecuteDeleteAsync();
        }
    }

    private static IQueryable<OutboxMessage> AuditMessagesForEntity(
        VenueDbContext context,
        Guid entityId
    ) =>
        context
            .OutboxMessages.AsNoTracking()
            .Where(message =>
                message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                && message.Content.Contains($"\"entityId\":\"{entityId:D}\"")
            );

    private static SchedulableResource NewResource(Guid tenantId) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FacilityResourceProfileId = Guid.NewGuid(),
            Name = $"Synthetic transaction audit {Guid.NewGuid():N}",
        };

    private static async Task EnsureOutboxTablesAsync(
        string connectionString,
        Guid tenantId,
        Guid actorId
    )
    {
        var services = new ServiceCollection()
            .AddScoped<PostgreSqlVenueDbContext>(_ =>
                CreateContext(connectionString, tenantId, actorId)
            )
            .BuildServiceProvider();
        await using (services)
        {
            var registry = new OutboxContextRegistry([
                new OutboxContextRegistration(typeof(PostgreSqlVenueDbContext)),
            ]);
            var initializer = new OutboxTableInitializer(
                services.GetRequiredService<IServiceScopeFactory>(),
                registry,
                NullLogger<OutboxTableInitializer>.Instance
            );
            await initializer.StartAsync(CancellationToken.None);
        }
    }

    private static CheckInReservationCommandHandler CreateCheckInHandler(
        VenueDbContext context,
        Guid tenantId,
        Guid actorId,
        Guid reservationId,
        IBookingStatusHistoryRepository? history = null
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        currentUser.HasPermission("reservations.check-in").Returns(true);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt(EncryptedReservationId).Returns(reservationId);
        ids.Encrypt(reservationId).Returns(EncryptedReservationId);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

        return new CheckInReservationCommandHandler(
            new ReservationRepository(context),
            new BookingIdempotencyRecordRepository(context),
            history ?? new BookingStatusHistoryRepository(context),
            new CapacityLedgerEntryRepository(context),
            new ResourceCapacityBucketRepository(context),
            ids,
            new VenueUnitOfWork(context),
            localizer,
            currentUser,
            NullLogger<CheckInReservationCommandHandler>.Instance,
            new SchedulableResourceRepository(context),
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    internal static MarkReservationNoShowCommandHandler CreateMarkNoShowHandler(
        VenueDbContext context,
        Guid tenantId,
        Guid actorId,
        Guid reservationId
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        currentUser.HasPermission("reservations.no-show").Returns(true);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt(EncryptedReservationId).Returns(reservationId);
        ids.Encrypt(reservationId).Returns(EncryptedReservationId);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

        return new MarkReservationNoShowCommandHandler(
            new ReservationRepository(context),
            new BookingIdempotencyRecordRepository(context),
            new BookingStatusHistoryRepository(context),
            new CapacityLedgerEntryRepository(context),
            new ResourceCapacityBucketRepository(context),
            ids,
            new VenueUnitOfWork(context),
            localizer,
            currentUser,
            NullLogger<MarkReservationNoShowCommandHandler>.Instance,
            new SchedulableResourceRepository(context),
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    internal static async Task<Core.Application.Common.Result<ReservationLifecycleActionResult>[]> RunConcurrentNoShowAsync(
        Func<IInterceptor[], VenueDbContext> createContext,
        Guid tenantId,
        Guid actorId,
        Guid reservationId,
        string idempotencyKey,
        string firstReason,
        string secondReason
    )
    {
        var barrier = new ReservationCompareAndSwapBarrierInterceptor();
        async Task<Core.Application.Common.Result<ReservationLifecycleActionResult>> ExecuteAsync(
            string reason
        )
        {
            await using var context = createContext([barrier]);
            var handler = CreateMarkNoShowHandler(context, tenantId, actorId, reservationId);
            return await handler.Handle(
                new MarkReservationNoShowCommand(EncryptedReservationId, idempotencyKey, reason),
                CancellationToken.None
            );
        }

        var results = await Task.WhenAll(ExecuteAsync(firstReason), ExecuteAsync(secondReason));
        return results;
    }

    internal static async Task ExerciseConfirmedCancellationAcceptanceAsync(
        Func<VenueDbContext> createContext,
        Guid tenantId,
        Guid actorId,
        string keyPrefix,
        bool withActiveHold = false
    )
    {
        const string operationName = "ResourceSchedulingBooking.CancelReservation";
        var resourceId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var idempotencyKey = $"{keyPrefix}-cancel-{Guid.NewGuid():N}";
        var slotStart = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc);
        var quota = Substitute.For<IQuotaCounterService>();
        if (withActiveHold)
        {
            quota
                .ReleaseReservationAsync(
                    tenantId,
                    QuotaResourceTypes.Reservation,
                    Arg.Any<CancellationToken>()
                )
                .Returns<Task>(_ =>
                    throw new InvalidOperationException("Synthetic quota provider outage.")
                );
        }

        await using (var migrationContext = createContext())
            await migrationContext.Database.MigrateAsync();
        await CleanupInterruptedCancellationFixtureAsync(createContext, keyPrefix);

        try
        {
            await using (var seed = createContext())
            {
                seed.SchedulableResources.Add(
                    new SchedulableResource
                    {
                        Id = resourceId,
                        TenantId = tenantId,
                        FacilityResourceProfileId = Guid.NewGuid(),
                        Name = $"Synthetic Venue cancellation resource {idempotencyKey}",
                        PublicationStatus = PublicationStatus.Published,
                    }
                );
                var reservation = new Reservation
                {
                    Id = reservationId,
                    TenantId = tenantId,
                    ReservationNumber = $"CN-{Guid.NewGuid():N}"[..20],
                    ResourceId = resourceId,
                    RequestedStartUtc = slotStart,
                    RequestedEndUtc = slotStart.AddHours(1),
                    Quantity = 1,
                    CustomerContactId = Guid.NewGuid(),
                    BookerContactId = Guid.NewGuid(),
                    PayerContactId = Guid.NewGuid(),
                };
                reservation.TransitionTo(ReservationStatus.Held);
                if (!withActiveHold)
                    reservation.TransitionTo(ReservationStatus.Confirmed);
                seed.Reservations.Add(reservation);

                if (withActiveHold)
                {
                    seed.BookingHolds.Add(
                        new BookingHold
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ReservationId = reservationId,
                            IdempotencyKey = $"{idempotencyKey}-hold",
                            Status = BookingHoldStatus.Active,
                            ExpiresAtUtc = slotStart.AddDays(1),
                        }
                    );
                }

                foreach (var bucketStartUtc in new[] { slotStart, slotStart.AddMinutes(30) })
                {
                    seed.ResourceCapacityBuckets.Add(
                        new ResourceCapacityBucket
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ResourceId = resourceId,
                            BucketStartUtc = bucketStartUtc,
                            ConsumedQuantity = 1,
                            Version = 0,
                            UpdatedAtUtc = slotStart,
                        }
                    );
                    seed.CapacityLedgerEntries.Add(
                        new CapacityLedgerEntry
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ResourceId = resourceId,
                            ReservationId = reservationId,
                            BucketStartUtc = bucketStartUtc,
                            DeltaQuantity = 1,
                            Reason = CapacityLedgerEntryReason.HoldCreated,
                        }
                    );
                }

                await seed.SaveChangesAsync();
            }

            await using (var firstContext = createContext())
            {
                var first = await CreateCancelReservationHandler(
                        firstContext,
                        tenantId,
                        actorId,
                        reservationId,
                        quota
                    )
                    .Handle(
                        new CancelReservationCommand(
                            EncryptedReservationId,
                            idempotencyKey,
                            "  Customer request  "
                        ),
                        CancellationToken.None
                    );
                Assert.True(first.IsSuccess, first.IsFailure ? first.Error.Message : null);
            }

            await using (var replayContext = createContext())
            {
                var handler = CreateCancelReservationHandler(
                    replayContext,
                    tenantId,
                    actorId,
                    reservationId,
                    quota
                );
                var replay = await handler.Handle(
                    new CancelReservationCommand(
                        EncryptedReservationId,
                        idempotencyKey,
                        "Customer request"
                    ),
                    CancellationToken.None
                );
                Assert.True(replay.IsSuccess, replay.IsFailure ? replay.Error.Message : null);
                var conflict = await handler.Handle(
                    new CancelReservationCommand(
                        EncryptedReservationId,
                        idempotencyKey,
                        "Facility closure"
                    ),
                    CancellationToken.None
                );
                Assert.False(conflict.IsSuccess);
                Assert.Equal(ErrorCodes.OperationConflict, conflict.Error.Code);
            }

            if (withActiveHold)
            {
                await quota
                    .Received(1)
                    .ReleaseReservationAsync(
                        tenantId,
                        QuotaResourceTypes.Reservation,
                        Arg.Any<CancellationToken>()
                    );

                await using var reconciliationContext = createContext();
                var clock = Substitute.For<IDateTimeProvider>();
                clock.UtcNow.Returns(new DateTime(2026, 10, 16, 12, 0, 0, DateTimeKind.Utc));
                var reconciliation = new BookingQuotaReconciliationJob(
                    new BookingStatusHistoryRepository(reconciliationContext),
                    new BookingHoldRepository(reconciliationContext),
                    quota,
                    clock,
                    NullLogger<BookingQuotaReconciliationJob>.Instance
                );
                await reconciliation.ExecuteAsync();
                await quota
                    .Received(1)
                    .ReconcileAsync(
                        tenantId,
                        QuotaResourceTypes.Reservation,
                        used: 0,
                        reserved: 0,
                        new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc),
                        Arg.Any<CancellationToken>()
                    );
            }

            await using var verification = createContext();
            var persistedReservation = await verification
                .Reservations.AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == reservationId);
            Assert.Equal(ReservationStatus.Cancelled, persistedReservation.Status);
            var history = await verification
                .BookingStatusHistories.AsNoTracking()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ReservationId == reservationId
                    && row.TransitionCode == "T13"
                )
                .ToListAsync();
            Assert.Equal("Customer request", Assert.Single(history).Reason);
            Assert.Single(
                await verification
                    .BookingIdempotencyRecords.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && row.OperationName == operationName
                        && row.Key == idempotencyKey
                    )
                    .ToListAsync()
            );
            var buckets = await verification
                .ResourceCapacityBuckets.AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                .ToListAsync();
            Assert.Equal(2, buckets.Count);
            Assert.All(buckets, bucket =>
            {
                Assert.Equal(0, bucket.ConsumedQuantity);
                Assert.Equal(1, bucket.Version);
            });
            var releases = await verification
                .CapacityLedgerEntries.AsNoTracking()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ReservationId == reservationId
                    && row.Reason == CapacityLedgerEntryReason.ReservationCancelled
                )
                .ToListAsync();
            Assert.Equal(2, releases.Count);
            Assert.All(releases, entry => Assert.Equal(-1, entry.DeltaQuantity));
        }
        finally
        {
            await using var cleanup = createContext();
            await cleanup
                .BookingIdempotencyRecords.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.OperationName == operationName
                    && row.Key == idempotencyKey
                )
                .ExecuteDeleteAsync();
            await cleanup
                .CapacityLedgerEntries.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .BookingStatusHistories.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .BookingHolds.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .ResourceCapacityBuckets.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                .ExecuteDeleteAsync();
            await cleanup
                .Reservations.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resourceId)
                .ExecuteDeleteAsync();
        }
    }

    private static async Task CleanupInterruptedCancellationFixtureAsync(
        Func<VenueDbContext> createContext,
        string keyPrefix
    )
    {
        // A prior failed test run seeded this exact test-only resource label but failed before
        // cleanup reached its active-hold FK. New fixtures include their unique receipt key in the
        // name; this narrowly removes only leftovers from that earlier fixture version.
        await using var context = createContext();
        var leftovers = await context
            .SchedulableResources.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(resource => resource.Name == "Synthetic Venue cancellation resource")
            .Select(resource => new { resource.Id, resource.TenantId })
            .ToListAsync();
        foreach (var resource in leftovers)
        {
            var reservationIds = await context
                .Reservations.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(reservation =>
                    reservation.TenantId == resource.TenantId
                    && reservation.ResourceId == resource.Id
                )
                .Select(reservation => reservation.Id)
                .ToListAsync();
            await context
                .BookingIdempotencyRecords.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == resource.TenantId
                    && row.OperationName == "ResourceSchedulingBooking.CancelReservation"
                    && row.Key.StartsWith($"{keyPrefix}-cancel-")
                )
                .ExecuteDeleteAsync();
            await context
                .CapacityLedgerEntries.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == resource.TenantId && reservationIds.Contains(row.ReservationId)
                )
                .ExecuteDeleteAsync();
            await context
                .BookingStatusHistories.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == resource.TenantId && reservationIds.Contains(row.ReservationId)
                )
                .ExecuteDeleteAsync();
            await context
                .BookingHolds.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == resource.TenantId && reservationIds.Contains(row.ReservationId)
                )
                .ExecuteDeleteAsync();
            await context
                .ResourceCapacityBuckets.IgnoreQueryFilters()
                .Where(row => row.TenantId == resource.TenantId && row.ResourceId == resource.Id)
                .ExecuteDeleteAsync();
            await context
                .Reservations.IgnoreQueryFilters()
                .Where(row => row.TenantId == resource.TenantId && reservationIds.Contains(row.Id))
                .ExecuteDeleteAsync();
            await context
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == resource.TenantId && row.Id == resource.Id)
                .ExecuteDeleteAsync();
        }
    }

    private static CancelReservationCommandHandler CreateCancelReservationHandler(
        VenueDbContext context,
        Guid tenantId,
        Guid actorId,
        Guid reservationId,
        IQuotaCounterService quotaCounterService
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        currentUser.HasPermission("reservations.cancel").Returns(true);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt(EncryptedReservationId).Returns(reservationId);
        ids.Encrypt(reservationId).Returns(EncryptedReservationId);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

        return new CancelReservationCommandHandler(
            new ReservationRepository(context),
            new BookingIdempotencyRecordRepository(context),
            new BookingStatusHistoryRepository(context),
            new CapacityLedgerEntryRepository(context),
            new ResourceCapacityBucketRepository(context),
            new BookingHoldRepository(context),
            quotaCounterService,
            ids,
            new VenueUnitOfWork(context),
            localizer,
            currentUser,
            NullLogger<CancelReservationCommandHandler>.Instance,
            new SchedulableResourceRepository(context),
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static async Task RemoveNoShowRowsAsync(
        string connectionString,
        Guid tenantId,
        Guid resourceId,
        Guid reservationId,
        string idempotencyKey
    )
    {
        await using var context = CreateContext(connectionString, tenantId, Guid.NewGuid());
        await context
            .BookingIdempotencyRecords.IgnoreQueryFilters()
            .Where(row =>
                row.TenantId == tenantId
                && row.OperationName == "ResourceSchedulingBooking.MarkReservationNoShow"
                && row.Key == idempotencyKey
            )
            .ExecuteDeleteAsync();
        await context
            .CapacityLedgerEntries.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
            .ExecuteDeleteAsync();
        await context
            .BookingStatusHistories.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
            .ExecuteDeleteAsync();
        await context
            .ResourceCapacityBuckets.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
            .ExecuteDeleteAsync();
        await context
            .Reservations.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == reservationId)
            .ExecuteDeleteAsync();
        await context
            .SchedulableResources.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == resourceId)
            .ExecuteDeleteAsync();
    }

    private static async Task<(Guid ResourceId, Guid ReservationId)> SeedConfirmedReservationAsync(
        string connectionString,
        Guid tenantId
    )
    {
        var resourceId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        await using var context = CreateContext(connectionString, tenantId, Guid.NewGuid());
        context.SchedulableResources.Add(
            new SchedulableResource
            {
                Id = resourceId,
                TenantId = tenantId,
                FacilityResourceProfileId = Guid.NewGuid(),
                Name = "Synthetic Venue PostgreSQL resource",
                PublicationStatus = PublicationStatus.Published,
            }
        );

        var reservation = new Reservation
        {
            Id = reservationId,
            TenantId = tenantId,
            ReservationNumber = $"PG-{Guid.NewGuid():N}"[..20],
            ResourceId = resourceId,
            RequestedStartUtc = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc),
            Quantity = 1,
            CustomerContactId = Guid.NewGuid(),
            BookerContactId = Guid.NewGuid(),
            PayerContactId = Guid.NewGuid(),
        };
        reservation.TransitionTo(ReservationStatus.Held);
        reservation.TransitionTo(ReservationStatus.Confirmed);
        context.Reservations.Add(reservation);
        await context.SaveChangesAsync();
        return (resourceId, reservationId);
    }

    private static async Task RemoveSyntheticRowsAsync(
        string connectionString,
        Guid tenantId,
        Guid resourceId,
        Guid reservationId
    )
    {
        await using var context = CreateContext(connectionString, tenantId, Guid.NewGuid());
        await context
            .BookingIdempotencyRecords.IgnoreQueryFilters()
            .Where(row =>
                row.TenantId == tenantId
                && row.OperationName == "ResourceSchedulingBooking.CheckInReservation"
            )
            .ExecuteDeleteAsync();
        await context
            .BookingStatusHistories.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
            .ExecuteDeleteAsync();
        await context
            .Reservations.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == reservationId)
            .ExecuteDeleteAsync();
        await context
            .SchedulableResources.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == resourceId)
            .ExecuteDeleteAsync();
    }

    private static PostgreSqlVenueDbContext CreateContext(
        string connectionString,
        Guid tenantId,
        Guid actorId,
        params IInterceptor[] interceptors
    ) =>
        CreateContext(
            connectionString,
            tenantId,
            actorId,
            enableRetryOnFailure: false,
            interceptors
        );

    private static PostgreSqlVenueDbContext CreateRetryContext(
        string connectionString,
        Guid tenantId,
        Guid actorId,
        params IInterceptor[] interceptors
    ) =>
        CreateContext(
            connectionString,
            tenantId,
            actorId,
            enableRetryOnFailure: true,
            interceptors
        );

    private static PostgreSqlVenueDbContext CreateContext(
        string connectionString,
        Guid tenantId,
        Guid actorId,
        bool enableRetryOnFailure,
        IInterceptor[] interceptors
    )
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlVenueDbContext>().UseNpgsql(
            connectionString,
            provider =>
            {
                provider.MigrationsAssembly(
                    typeof(PostgreSqlVenueDbContext).Assembly.GetName().Name
                );
                if (enableRetryOnFailure)
                    provider.EnableRetryOnFailure(3, TimeSpan.FromSeconds(1), null);
            }
        );
        if (interceptors.Length > 0)
            optionsBuilder.AddInterceptors(interceptors);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        return new PostgreSqlVenueDbContext(
            optionsBuilder.Options,
            new DatabaseOptions
            {
                Mode = "Multi",
                Provider = "PostgreSql",
                ConnectionString = connectionString,
                EnableRetryOnFailure = enableRetryOnFailure,
            },
            currentUser
        );
    }

    /// <summary>
    /// Holds both T06 requests at the database hold-status update so the provider test proves
    /// that independent scopes contend at the compare-and-swap, rather than merely overlapping
    /// somewhere earlier in the handler pipeline.
    /// </summary>
    internal sealed class HoldConversionCommandBarrier : DbCommandInterceptor
    {
        private readonly TaskCompletionSource _bothArrived = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _arrivalCount;

        public int ArrivalCount => Volatile.Read(ref _arrivalCount);

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var sql = command.CommandText.TrimStart();
            if (
                sql.StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)
                && (
                    sql.Contains("BookingHolds", StringComparison.OrdinalIgnoreCase)
                    || sql.Contains("booking_holds", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                if (Interlocked.Increment(ref _arrivalCount) == 2)
                    _bothArrived.TrySetResult();

                await _bothArrived.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }

            return result;
        }
    }

    private sealed class FailOnceBeforeSaveInterceptor : SaveChangesInterceptor
    {
        private int _shouldFail = 1;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (Interlocked.Exchange(ref _shouldFail, 0) == 1)
                throw new InvalidOperationException("synthetic failure before database commit");

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class FailNamedResourceOnceInterceptor(string resourceName)
        : SaveChangesInterceptor
    {
        private int _hasFailed;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var shouldFail =
                eventData
                    .Context?.ChangeTracker.Entries<SchedulableResource>()
                    .Any(entry =>
                        entry.State == EntityState.Added && entry.Entity.Name == resourceName
                    ) == true;

            if (shouldFail && Interlocked.Exchange(ref _hasFailed, 1) == 0)
                throw new InvalidOperationException("Synthetic persistence failure.");

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved disposable PostgreSQL scratch database."
            );

        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback =
            string.Equals(builder.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(builder.Host, out var address) && IPAddress.IsLoopback(address));
        var explicitlyApprovedHost = Environment.GetEnvironmentVariable(
            ApprovedDevelopmentHostVariable
        );
        var isAllowlistedDevelopmentHost =
            !string.IsNullOrWhiteSpace(explicitlyApprovedHost)
            && string.Equals(
                builder.Host,
                explicitlyApprovedHost,
                StringComparison.OrdinalIgnoreCase
            );
        if (
            (!isLoopback && !isAllowlistedDevelopmentHost)
            || !string.Equals(builder.Database, ApprovedDatabase, StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                "Venue acceptance requires the exact approved scratch database on loopback or an explicitly allowlisted development host."
            );
        }

        return connectionString;
    }
}

public sealed class VenuePostgreSqlFactAttribute : FactAttribute
{
    public VenuePostgreSqlFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    VenuePostgreSqlAcceptanceTests.ConnectionVariable
                )
            )
        )
            Skip =
                $"Set {VenuePostgreSqlAcceptanceTests.ConnectionVariable} to run against the approved disposable PostgreSQL database.";
    }
}

public sealed class VenueSqlServerAcceptanceTests
{
    private static readonly JsonSerializerOptions OutboxJsonOptions = new(
        JsonSerializerDefaults.Web
    );
    public const string ConnectionVariable = "SCRIPE_VENUE_SQLSERVER_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_VENUE_SQLSERVER_TEST";

    [VenueSqlServerFact]
    public async Task Schema_alignment_migration_down_up_preserves_venue_rows()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (var seed = CreateContext(connectionString, tenantId, actorId))
            {
                seed.SchedulableResources.Add(
                    new SchedulableResource
                    {
                        Id = resourceId,
                        TenantId = tenantId,
                        FacilityResourceProfileId = Guid.NewGuid(),
                        Name = "Synthetic schema transfer preservation resource",
                    }
                );
                await seed.SaveChangesAsync();
            }

            await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            {
                var transfer =
                    new global::Venue.Infrastructure.Migrations.SqlServer.AlignVenueSqlServerModuleSchema();
                await using var transaction =
                    await migrationContext.Database.BeginTransactionAsync();
                await RetainedSqlServerOperation.ApplyAsync(
                    migrationContext,
                    transfer,
                    reverse: true
                );
                var resourceInOriginalSchema = await migrationContext
                    .Database.SqlQuery<Guid>(
                        $"SELECT [Id] AS [Value] FROM [dbo].[SchedulableResources] WHERE [Id] = {resourceId} AND [TenantId] = {tenantId}"
                    )
                    .SingleAsync();
                Assert.Equal(resourceId, resourceInOriginalSchema);

                await RetainedSqlServerOperation.ApplyAsync(
                    migrationContext,
                    transfer,
                    reverse: false
                );
                Assert.True(
                    await migrationContext
                        .SchedulableResources.AsNoTracking()
                        .AnyAsync(resource =>
                            resource.TenantId == tenantId && resource.Id == resourceId
                        )
                );
                await transaction.RollbackAsync();
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.True(
                await verification
                    .SchedulableResources.AsNoTracking()
                    .AnyAsync(resource =>
                        resource.TenantId == tenantId && resource.Id == resourceId
                    )
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup.Database.MigrateAsync();
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(resource => resource.TenantId == tenantId && resource.Id == resourceId)
                .ExecuteDeleteAsync();
        }
    }

    [VenueSqlServerFact]
    public async Task Concurrent_first_use_holds_commit_one_booking_and_one_capacity_allocation()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var reservationIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var idempotencyKeys = new[]
        {
            $"ss-first-hold-{Guid.NewGuid():N}",
            $"ss-first-hold-{Guid.NewGuid():N}",
        };
        const string operationName = "ResourceSchedulingBooking.CreateHold";
        var interval = new TimeInterval(
            new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc)
        );

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (var seed = CreateContext(connectionString, tenantId, actorId))
            {
                seed.SchedulableResources.Add(
                    new SchedulableResource
                    {
                        Id = resourceId,
                        TenantId = tenantId,
                        FacilityResourceProfileId = Guid.NewGuid(),
                        Name = "Synthetic SQL Server concurrent first-use hold resource",
                        Capacity = new CapacityPolicy { MaxConcurrentUsage = 1 },
                        PublicationStatus = PublicationStatus.Published,
                    }
                );

                foreach (var reservationId in reservationIds)
                    seed.Reservations.Add(
                        new Reservation
                        {
                            Id = reservationId,
                            TenantId = tenantId,
                            ReservationNumber = $"R{Guid.NewGuid():N}"[..20],
                            ResourceId = resourceId,
                            RequestedStartUtc = interval.StartUtc,
                            RequestedEndUtc = interval.EndUtc,
                            Quantity = 1,
                            CustomerContactId = Guid.NewGuid(),
                            BookerContactId = Guid.NewGuid(),
                            PayerContactId = Guid.NewGuid(),
                        }
                    );

                await seed.SaveChangesAsync();
            }

            var barrier = new SqlServerTwoSaveBarrierInterceptor();
            await using var firstContext = CreateContext(
                connectionString,
                tenantId,
                actorId,
                barrier
            );
            await using var secondContext = CreateContext(
                connectionString,
                tenantId,
                actorId,
                barrier
            );
            var quota = Substitute.For<IQuotaCounterService>();
            quota
                .TryReserveSlotAsync(
                    tenantId,
                    QuotaResourceTypes.Reservation,
                    Arg.Any<CancellationToken>()
                )
                .Returns(true);
            var features = Substitute.For<IFeatureChecker>();
            features
                .GetLimitAsync(tenantId, "Venue.MaxActiveHolds", Arg.Any<CancellationToken>())
                .Returns(-1);
            var availability = Substitute.For<IAvailabilityProjectionResolver>();
            availability
                .ResolveAsync(resourceId, interval, Arg.Any<CancellationToken>())
                .Returns(Result.Success(new AvailabilityProjection(resourceId, [interval])));
            var localizer = Substitute.For<ILocalizer>();
            localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
            localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

            CreateHoldCommandHandler CreateHandler(
                SqlServerVenueDbContext context,
                Guid reservationId
            )
            {
                var currentUser = Substitute.For<ICurrentUser>();
                currentUser.TenantId.Returns(tenantId);
                currentUser.EffectiveTenantId.Returns(tenantId);
                currentUser.Id.Returns(actorId);
                currentUser.HasPermission("booking-holds.create").Returns(true);

                var ids = Substitute.For<IIdEncryptionService>();
                var reservationToken = reservationId.ToString("D");
                ids.TryDecrypt(reservationToken).Returns(reservationId);
                ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("D"));

                var reservations = new ReservationRepository(context);
                var allocator = new CapacityBucketAllocator(
                    reservations,
                    new ResourceCapacityBucketRepository(context),
                    localizer
                );

                return new CreateHoldCommandHandler(
                    reservations,
                    new BookingRequestRepository(context),
                    new BookingHoldRepository(context),
                    new BookingIdempotencyRecordRepository(context),
                    new BookingStatusHistoryRepository(context),
                    new CapacityLedgerEntryRepository(context),
                    new SchedulableResourceRepository(context),
                    availability,
                    allocator,
                    quota,
                    ids,
                    new VenueUnitOfWork(context),
                    localizer,
                    currentUser,
                    NullLogger<CreateHoldCommandHandler>.Instance,
                    VenueOperationalScopeGuardTestDouble.Allow(),
                    features
                );
            }

            async Task<(
                int Index,
                Result<CreateHoldResult>? Result,
                Exception? Exception
            )> RunFirstAttemptAsync(int index)
            {
                try
                {
                    var result = await CreateHandler(
                            index == 0 ? firstContext : secondContext,
                            reservationIds[index]
                        )
                        .Handle(
                            new CreateHoldCommand(
                                reservationIds[index].ToString("D"),
                                idempotencyKeys[index]
                            ),
                            CancellationToken.None
                        );
                    return (index, result, null);
                }
                catch (Exception exception)
                {
                    return (index, null, exception);
                }
            }

            var attempts = await Task.WhenAll(RunFirstAttemptAsync(0), RunFirstAttemptAsync(1));
            Assert.True(barrier.BothArrived);
            var results = attempts.ToList();
            var retriedCount = 0;
            foreach (var attempt in attempts.Where(attempt => attempt.Exception is not null))
            {
                // SQL Server may choose one same-key bucket insert transaction as a deadlock
                // victim while the other commits. The public operation is safe to retry with the
                // original business-intent key after its transaction is rolled back.
                var sqlException = Assert.IsType<SqlException>(
                    attempt.Exception!.GetBaseException()
                );
                Assert.Equal(1205, sqlException.Number);

                await using var retryContext = CreateContext(connectionString, tenantId, actorId);
                var retryResult = await CreateHandler(retryContext, reservationIds[attempt.Index])
                    .Handle(
                        new CreateHoldCommand(
                            reservationIds[attempt.Index].ToString("D"),
                            idempotencyKeys[attempt.Index]
                        ),
                        CancellationToken.None
                    );
                results[attempt.Index] = (attempt.Index, retryResult, null);
                retriedCount++;
            }

            Assert.All(results, attempt => Assert.NotNull(attempt.Result));
            var finalResults = results.Select(attempt => attempt.Result!).ToArray();

            Assert.Single(finalResults, result => result.IsSuccess);
            var rejected = Assert.Single(finalResults, result => result.IsFailure);
            Assert.Equal(ErrorCodes.OperationConflict, rejected.Error.Code);

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.Single(
                await verification
                    .BookingHolds.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId && row.Status == BookingHoldStatus.Active
                    )
                    .ToListAsync()
            );
            Assert.Single(
                await verification
                    .Reservations.AsNoTracking()
                    .Where(row => row.TenantId == tenantId && row.Status == ReservationStatus.Held)
                    .ToListAsync()
            );
            Assert.Single(
                await verification
                    .BookingStatusHistories.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && reservationIds.Contains(row.ReservationId)
                        && row.TransitionCode == "T04"
                    )
                    .ToListAsync()
            );
            Assert.Equal(
                2,
                await verification
                    .CapacityLedgerEntries.AsNoTracking()
                    .CountAsync(row =>
                        row.TenantId == tenantId
                        && reservationIds.Contains(row.ReservationId)
                        && row.Reason == CapacityLedgerEntryReason.HoldCreated
                    )
            );
            var buckets = await verification
                .ResourceCapacityBuckets.AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                .ToListAsync();
            Assert.Equal(2, buckets.Count);
            Assert.All(buckets, bucket =>
            {
                Assert.Equal(1, bucket.ConsumedQuantity);
                Assert.Equal(1, bucket.Version);
            });
            Assert.Equal(
                2,
                await verification
                    .BookingIdempotencyRecords.AsNoTracking()
                    .CountAsync(row =>
                        row.TenantId == tenantId
                        && row.OperationName == operationName
                        && idempotencyKeys.Contains(row.Key)
                    )
            );
            await quota
                .Received(attempts.Length + retriedCount)
                .TryReserveSlotAsync(
                    tenantId,
                    QuotaResourceTypes.Reservation,
                    Arg.Any<CancellationToken>()
                );
            await quota
                .Received(
                    attempts.Count(attempt => attempt.Result?.IsFailure == true)
                        + attempts.Count(attempt => attempt.Exception is not null)
                        + retriedCount
                )
                .ReleaseReservationAsync(
                    tenantId,
                    QuotaResourceTypes.Reservation,
                    Arg.Any<CancellationToken>()
                );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .CapacityLedgerEntries.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId && reservationIds.Contains(row.ReservationId)
                )
                .ExecuteDeleteAsync();
            await cleanup
                .BookingHolds.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId && reservationIds.Contains(row.ReservationId)
                )
                .ExecuteDeleteAsync();
            await cleanup
                .BookingIdempotencyRecords.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.OperationName == operationName
                    && idempotencyKeys.Contains(row.Key)
                )
                .ExecuteDeleteAsync();
            await cleanup
                .BookingStatusHistories.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId && reservationIds.Contains(row.ReservationId)
                )
                .ExecuteDeleteAsync();
            await cleanup
                .ResourceCapacityBuckets.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                .ExecuteDeleteAsync();
            await cleanup
                .Reservations.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && reservationIds.Contains(row.Id))
                .ExecuteDeleteAsync();
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resourceId)
                .ExecuteDeleteAsync();
        }
    }

    [VenueSqlServerFact]
    public async Task Outbox_failure_diagnostics_do_not_persist_or_log_exception_payloads()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var messageId = Guid.NewGuid();
        var sensitiveSentinel = $"sqlserver-outbox-sensitive-{Guid.NewGuid():N}";
        var @event = new SqlServerOutboxRedactionEvent(sensitiveSentinel);

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();

        await using (var seed = CreateContext(connectionString, tenantId, actorId))
        {
            seed.OutboxMessages.Add(
                new OutboxMessage
                {
                    Id = messageId,
                    Type = typeof(SqlServerOutboxRedactionEvent).AssemblyQualifiedName!,
                    Content = JsonSerializer.Serialize(@event, OutboxJsonOptions),
                    OccurredOn = DateTime.UtcNow,
                }
            );
            await seed.SaveChangesAsync();
        }

        var logger = new SqlServerOutboxFailureLogger();
        var services = new ServiceCollection();
        services.AddSingleton<IDistributedLock>(
            new Core.Infrastructure.Locking.InMemoryDistributedLock(
                NullLogger<Core.Infrastructure.Locking.InMemoryDistributedLock>.Instance
            )
        );
        services.AddScoped<SqlServerVenueDbContext>(_ =>
            CreateContext(connectionString, tenantId, actorId)
        );
        services.AddScoped<IDomainEventPublisher>(_ => new SqlServerFailingDomainEventPublisher(
            sensitiveSentinel
        ));
        services.AddSingleton<Microsoft.Extensions.Logging.ILogger<OutboxProcessorJob>>(logger);

        try
        {
            await using (var provider = services.BuildServiceProvider())
            {
                var processor = new OutboxProcessorJob(
                    provider.GetRequiredService<IServiceScopeFactory>(),
                    new OutboxContextRegistry([
                        new OutboxContextRegistration(typeof(SqlServerVenueDbContext)),
                    ]),
                    provider.GetRequiredService<IDistributedLock>(),
                    logger
                );
                await processor.ExecuteAsync();
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            var message = await verification
                .OutboxMessages.AsNoTracking()
                .SingleAsync(row => row.Id == messageId);
            Assert.Null(message.ProcessedOn);
            Assert.Equal(1, message.RetryCount);
            Assert.Equal("TimeoutException", message.Error);
            Assert.DoesNotContain(sensitiveSentinel, message.Error, StringComparison.Ordinal);
            Assert.DoesNotContain(logger.Entries, entry =>
                entry.Contains(sensitiveSentinel, StringComparison.Ordinal)
            );
            Assert.All(logger.Exceptions, exception => Assert.Null(exception));
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup.OutboxMessages.Where(row => row.Id == messageId).ExecuteDeleteAsync();
        }
    }

    [VenueSqlServerFact]
    public async Task Confirm_reservation_persists_one_receipt_and_replays_without_repeating_effects()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var holdId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var changedQuoteId = Guid.NewGuid();
        var snapshotId = Guid.NewGuid();
        var key = $"sqlserver-confirm-{Guid.NewGuid():N}";
        var nowUtc = new DateTime(2026, 10, 20, 8, 5, 0, DateTimeKind.Utc);
        var reservationToken = reservationId.ToString("D");
        var quoteToken = quoteId.ToString("D");
        var changedQuoteToken = changedQuoteId.ToString("D");
        const string operationName = "ResourceSchedulingBooking.ConfirmReservation";

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await InitializeOutboxTablesAsync(connectionString, tenantId, actorId);

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        var priceSnapshots = Substitute.For<IPriceSnapshotCaptureService>();
        priceSnapshots
            .CapturePendingAsync(
                Arg.Any<PriceSnapshotCaptureRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new PriceSnapshotCaptureResult(snapshotId, WasIdempotentReplay: false)
                )
            );
        priceSnapshots
            .MarkBoundAsync(
                tenantId,
                snapshotId,
                reservationId,
                actorId,
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        try
        {
            await using (var seed = CreateContext(connectionString, tenantId, actorId))
            {
                seed.SchedulableResources.Add(
                    new SchedulableResource
                    {
                        Id = resourceId,
                        TenantId = tenantId,
                        FacilityResourceProfileId = Guid.NewGuid(),
                        Name = "Synthetic SQL Server confirmation resource",
                        PublicationStatus = PublicationStatus.Published,
                    }
                );
                var reservation = new Reservation
                {
                    Id = reservationId,
                    TenantId = tenantId,
                    ReservationNumber = $"SQL-{Guid.NewGuid():N}"[..20],
                    ResourceId = resourceId,
                    RequestedStartUtc = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc),
                    RequestedEndUtc = new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc),
                    Quantity = 1,
                    CustomerContactId = Guid.NewGuid(),
                    BookerContactId = Guid.NewGuid(),
                    PayerContactId = Guid.NewGuid(),
                };
                reservation.TransitionTo(ReservationStatus.Held);
                seed.Reservations.Add(reservation);
                seed.BookingHolds.Add(
                    new BookingHold
                    {
                        Id = holdId,
                        TenantId = tenantId,
                        ReservationId = reservationId,
                        IdempotencyKey = $"sqlserver-hold-{Guid.NewGuid():N}",
                        Status = BookingHoldStatus.Active,
                        ExpiresAtUtc = nowUtc.AddMinutes(25),
                    }
                );
                await seed.SaveChangesAsync();
            }

            var command = new ConfirmReservationCommand(reservationToken, key, quoteToken);
            // Exercise independent request scopes concurrently so the provider-level hold CAS and
            // committed receipt recovery are tested under contention, not only sequential replay.
            var holdConversionBarrier =
                new VenuePostgreSqlAcceptanceTests.HoldConversionCommandBarrier();
            await using (
                var concurrentContextA = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    holdConversionBarrier
                )
            )
            await using (
                var concurrentContextB = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    holdConversionBarrier
                )
            )
            {
                var concurrentResults = await Task.WhenAll(
                    VenuePostgreSqlAcceptanceTests
                        .CreateConfirmReservationHandler(
                            concurrentContextA,
                            tenantId,
                            actorId,
                            reservationId,
                            nowUtc,
                            quotaCounter,
                            priceSnapshots
                        )
                        .Handle(command, CancellationToken.None),
                    VenuePostgreSqlAcceptanceTests
                        .CreateConfirmReservationHandler(
                            concurrentContextB,
                            tenantId,
                            actorId,
                            reservationId,
                            nowUtc,
                            quotaCounter,
                            priceSnapshots
                        )
                        .Handle(command, CancellationToken.None)
                );

                Assert.Equal(2, holdConversionBarrier.ArrivalCount);
                Assert.All(concurrentResults, result =>
                {
                    Assert.True(result.IsSuccess);
                    Assert.Equal(reservationToken, result.Value.ReservationId);
                    Assert.Equal(holdId.ToString("D"), result.Value.BookingHoldId);
                });
            }

            await using (var replayContext = CreateContext(connectionString, tenantId, actorId))
            {
                var replayResult = await VenuePostgreSqlAcceptanceTests
                    .CreateConfirmReservationHandler(
                        replayContext,
                        tenantId,
                        actorId,
                        reservationId,
                        nowUtc,
                        quotaCounter,
                        priceSnapshots
                    )
                    .Handle(command, CancellationToken.None);
                Assert.True(replayResult.IsSuccess);

                var changedPayload = command with { PriceQuoteId = changedQuoteToken };
                var conflict = await VenuePostgreSqlAcceptanceTests
                    .CreateConfirmReservationHandler(
                        replayContext,
                        tenantId,
                        actorId,
                        reservationId,
                        nowUtc,
                        quotaCounter,
                        priceSnapshots
                    )
                    .Handle(changedPayload, CancellationToken.None);
                Assert.False(conflict.IsSuccess);
                Assert.Equal(ErrorCodes.OperationConflict, conflict.Error.Code);
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            var persistedReservation = await verification
                .Reservations.AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == reservationId);
            Assert.Equal(ReservationStatus.Confirmed, persistedReservation.Status);
            Assert.Equal(snapshotId, persistedReservation.PriceSnapshotId);
            var persistedHold = await verification
                .BookingHolds.AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == holdId);
            Assert.Equal(BookingHoldStatus.Converted, persistedHold.Status);
            Assert.Single(
                await verification
                    .BookingIdempotencyRecords.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && row.OperationName == operationName
                        && row.Key == key
                    )
                    .ToListAsync()
            );
            Assert.Single(
                await verification
                    .BookingStatusHistories.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && row.ReservationId == reservationId
                        && row.TransitionCode == "T06"
                    )
                    .ToListAsync()
            );
            var conversionLedger = await verification
                .CapacityLedgerEntries.AsNoTracking()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ReservationId == reservationId
                    && row.Reason == CapacityLedgerEntryReason.HoldConverted
                )
                .ToListAsync();
            Assert.Equal(0, Assert.Single(conversionLedger).DeltaQuantity);
            var handoffMessages = await verification
                .OutboxMessages.AsNoTracking()
                .Where(row =>
                    row.Type
                    == typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            Assert.Single(handoffMessages, row =>
                row.Content.Contains(reservationId.ToString("D"))
            );
            await quotaCounter
                .Received(1)
                .ConfirmReservationAsync(
                    tenantId,
                    QuotaResourceTypes.Reservation,
                    Arg.Any<CancellationToken>()
                );
            await priceSnapshots
                .Received(1)
                .CapturePendingAsync(
                    Arg.Is<PriceSnapshotCaptureRequest>(request =>
                        request.ReservationId == reservationId && request.PriceQuoteId == quoteId
                    ),
                    Arg.Any<CancellationToken>()
                );
            await priceSnapshots
                .Received(1)
                .MarkBoundAsync(
                    tenantId,
                    snapshotId,
                    reservationId,
                    actorId,
                    Arg.Any<CancellationToken>()
                );

            await VenuePostgreSqlAcceptanceTests.ExerciseConcurrentConfirmPayloadConflictAsync(
                (cs, tenant, actor, interceptors) => CreateContext(cs, tenant, actor, interceptors),
                connectionString,
                tenantId,
                actorId,
                nowUtc,
                "sqlserver"
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            var handoffMessages = await cleanup
                .OutboxMessages.AsNoTracking()
                .Where(row =>
                    row.Type
                    == typeof(ReservationCommercialSnapshotBoundEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            var handoffIds = handoffMessages
                .Where(row => row.Content.Contains(reservationId.ToString("D")))
                .Select(row => row.Id)
                .ToArray();
            if (handoffIds.Length > 0)
            {
                await cleanup
                    .OutboxMessages.Where(row => handoffIds.Contains(row.Id))
                    .ExecuteDeleteAsync();
            }

            await cleanup
                .BookingIdempotencyRecords.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId && row.OperationName == operationName && row.Key == key
                )
                .ExecuteDeleteAsync();
            await cleanup
                .CapacityLedgerEntries.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .BookingStatusHistories.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .BookingHolds.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == holdId)
                .ExecuteDeleteAsync();
            await cleanup
                .Reservations.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resourceId)
                .ExecuteDeleteAsync();
        }
    }

    [VenueSqlServerFact]
    public Task Confirmed_cancellation_receipt_replays_reason_and_conflicts_on_change()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        return VenuePostgreSqlAcceptanceTests.ExerciseConfirmedCancellationAcceptanceAsync(
            () => CreateContext(connectionString, tenantId, actorId),
            tenantId,
            actorId,
            "sqlserver"
        );
    }

    [VenueSqlServerFact]
    public Task Held_cancellation_repairs_failed_quota_release_from_committed_source_state()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        return VenuePostgreSqlAcceptanceTests.ExerciseConfirmedCancellationAcceptanceAsync(
            () => CreateContext(connectionString, tenantId, actorId),
            tenantId,
            actorId,
            "sqlserver-held",
            withActiveHold: true
        );
    }

    [VenueSqlServerFact]
    public async Task No_show_receipt_replays_same_reason_and_conflicts_on_changed_reason()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var idempotencyKey = $"sqlserver-no-show-{Guid.NewGuid():N}";
        var operationName = "ResourceSchedulingBooking.MarkReservationNoShow";
        var slotStart = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc);

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (var seed = CreateContext(connectionString, tenantId, actorId))
            {
                seed.SchedulableResources.Add(
                    new SchedulableResource
                    {
                        Id = resourceId,
                        TenantId = tenantId,
                        FacilityResourceProfileId = Guid.NewGuid(),
                        Name = "Synthetic SQL Server no-show resource",
                        PublicationStatus = PublicationStatus.Published,
                    }
                );
                var reservation = new Reservation
                {
                    Id = reservationId,
                    TenantId = tenantId,
                    ReservationNumber = $"SQL-{Guid.NewGuid():N}"[..20],
                    ResourceId = resourceId,
                    RequestedStartUtc = slotStart,
                    RequestedEndUtc = slotStart.AddHours(1),
                    Quantity = 1,
                    CustomerContactId = Guid.NewGuid(),
                    BookerContactId = Guid.NewGuid(),
                    PayerContactId = Guid.NewGuid(),
                };
                reservation.TransitionTo(ReservationStatus.Held);
                reservation.TransitionTo(ReservationStatus.Confirmed);
                seed.Reservations.Add(reservation);

                foreach (var bucketStartUtc in new[] { slotStart, slotStart.AddMinutes(30) })
                {
                    seed.ResourceCapacityBuckets.Add(
                        new ResourceCapacityBucket
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ResourceId = resourceId,
                            BucketStartUtc = bucketStartUtc,
                            ConsumedQuantity = 1,
                            Version = 0,
                            UpdatedAtUtc = slotStart,
                        }
                    );
                    seed.CapacityLedgerEntries.Add(
                        new CapacityLedgerEntry
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ResourceId = resourceId,
                            ReservationId = reservationId,
                            BucketStartUtc = bucketStartUtc,
                            DeltaQuantity = 1,
                            Reason = CapacityLedgerEntryReason.HoldCreated,
                        }
                    );
                }

                await seed.SaveChangesAsync();
            }

            var race = await VenuePostgreSqlAcceptanceTests.RunConcurrentNoShowAsync(
                interceptors => CreateContext(connectionString, tenantId, actorId, interceptors),
                tenantId,
                actorId,
                reservationId,
                idempotencyKey,
                "Customer did not arrive",
                "Facility closure"
            );
            var conflictResult = Assert.Single(race, result => result.IsFailure);
            Assert.Single(race, result => result.IsSuccess);
            Assert.Equal(ErrorCodes.OperationConflict, conflictResult.Error.Code);

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            var reservationAfter = await verification
                .Reservations.AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == reservationId);
            Assert.Equal(ReservationStatus.NoShow, reservationAfter.Status);
            var history = await verification
                .BookingStatusHistories.AsNoTracking()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ReservationId == reservationId
                    && row.TransitionCode == "T12"
                )
                .ToListAsync();
            var historyRow = Assert.Single(history);
            Assert.Contains(
                historyRow.Reason,
                new[] { "Customer did not arrive", "Facility closure" }
            );
            Assert.Single(
                await verification
                    .BookingIdempotencyRecords.AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && row.OperationName == operationName
                        && row.Key == idempotencyKey
                    )
                    .ToListAsync()
            );
            var buckets = await verification
                .ResourceCapacityBuckets.AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                .ToListAsync();
            Assert.Equal(2, buckets.Count);
            Assert.All(buckets, bucket =>
            {
                Assert.Equal(0, bucket.ConsumedQuantity);
                Assert.Equal(1, bucket.Version);
            });
            var releaseEntries = await verification
                .CapacityLedgerEntries.AsNoTracking()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ReservationId == reservationId
                    && row.Reason == CapacityLedgerEntryReason.ReservationMarkedNoShow
                )
                .ToListAsync();
            Assert.Equal(2, releaseEntries.Count);
            Assert.All(releaseEntries, entry => Assert.Equal(-1, entry.DeltaQuantity));

            await using (var replayContext = CreateContext(connectionString, tenantId, actorId))
            {
                var handler = VenuePostgreSqlAcceptanceTests.CreateMarkNoShowHandler(
                    replayContext,
                    tenantId,
                    actorId,
                    reservationId
                );
                Assert.True(
                    (
                        await handler.Handle(
                            new MarkReservationNoShowCommand(
                                "venue-postgresql-acceptance-reservation",
                                idempotencyKey,
                                $"  {historyRow.Reason}  "
                            ),
                            CancellationToken.None
                        )
                    ).IsSuccess
                );
                var losingPayload =
                    historyRow.Reason == "Customer did not arrive"
                        ? "Facility closure"
                        : "Customer did not arrive";
                var changedRetry = await handler.Handle(
                    new MarkReservationNoShowCommand(
                        "venue-postgresql-acceptance-reservation",
                        idempotencyKey,
                        losingPayload
                    ),
                    CancellationToken.None
                );
                Assert.False(changedRetry.IsSuccess);
                Assert.Equal(ErrorCodes.OperationConflict, changedRetry.Error.Code);
            }
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, Guid.NewGuid());
            await cleanup
                .BookingIdempotencyRecords.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.OperationName == operationName
                    && row.Key == idempotencyKey
                )
                .ExecuteDeleteAsync();
            await cleanup
                .CapacityLedgerEntries.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .BookingStatusHistories.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .ResourceCapacityBuckets.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                .ExecuteDeleteAsync();
            await cleanup
                .Reservations.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == reservationId)
                .ExecuteDeleteAsync();
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resourceId)
                .ExecuteDeleteAsync();
        }
    }

    [VenueSqlServerFact]
    public async Task Audit_outbox_commits_with_business_change_and_rolls_back_with_it()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var committedResource = NewSqlServerResource(tenantId);
        var rolledBackResource = NewSqlServerResource(tenantId);

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await InitializeOutboxTablesAsync(connectionString, tenantId, actorId);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            {
                await using (var transaction = await context.Database.BeginTransactionAsync())
                {
                    context.SchedulableResources.Add(committedResource);
                    await context.SaveChangesAsync();
                    Assert.Single(
                        await context
                            .OutboxMessages.AsNoTracking()
                            .Where(message =>
                                message.Type
                                == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                            )
                            .ToListAsync()
                    );

                    committedResource.Name = "Synthetic SQL Server committed audit update";
                    await context.SaveChangesAsync();
                    Assert.Equal(
                        2,
                        await context
                            .OutboxMessages.AsNoTracking()
                            .CountAsync(message =>
                                message.Type
                                == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                            )
                    );
                    await transaction.CommitAsync();
                }

                await using (var transaction = await context.Database.BeginTransactionAsync())
                {
                    context.SchedulableResources.Add(rolledBackResource);
                    await context.SaveChangesAsync();
                    await transaction.RollbackAsync();
                }
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.True(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == committedResource.Id)
            );
            Assert.False(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == rolledBackResource.Id)
            );

            var auditMessages = await verification
                .OutboxMessages.AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            Assert.Equal(2, auditMessages.Count);
            var auditLogs = auditMessages
                .Select(message =>
                    JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                        message.Content,
                        OutboxJsonOptions
                    )
                )
                .Where(auditEvent => auditEvent is not null)
                .Select(auditEvent => auditEvent!.AuditLog)
                .ToArray();
            Assert.Contains(auditLogs, audit =>
                audit.EventType == AuditEventTypes.Create
                && audit.EntityId == committedResource.Id.ToString()
            );
            Assert.Contains(auditLogs, audit =>
                audit.EventType == AuditEventTypes.Update
                && audit.EntityId == committedResource.Id.ToString()
                && audit.NewValues!.Contains(
                    "Synthetic SQL Server committed audit update",
                    StringComparison.Ordinal
                )
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId
                    && (row.Id == committedResource.Id || row.Id == rolledBackResource.Id)
                )
                .ExecuteDeleteAsync();
            await CleanupSqlServerAuditOutboxAsync(
                cleanup,
                committedResource.Id,
                rolledBackResource.Id
            );
        }
    }

    [VenueSqlServerFact]
    public async Task Unit_of_work_rollback_completes_after_request_cancellation_and_discards_audit()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resource = NewSqlServerResource(tenantId);
        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await InitializeOutboxTablesAsync(connectionString, tenantId, actorId);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            {
                using var unitOfWork = new UnitOfWork(context);
                await unitOfWork.BeginTransactionAsync();
                context.SchedulableResources.Add(resource);
                await unitOfWork.SaveChangesAsync();
                Assert.Single(context.OutboxMessages.Local);

                using var cancellation = new CancellationTokenSource();
                cancellation.Cancel();
                await unitOfWork.RollbackTransactionAsync(cancellation.Token);

                Assert.Empty(context.OutboxMessages.Local);
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.False(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == resource.Id)
            );
            Assert.Empty(
                await verification
                    .OutboxMessages.AsNoTracking()
                    .Where(message =>
                        message.Type
                            == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                        && message.Content.Contains(resource.Id.ToString())
                    )
                    .ToListAsync()
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resource.Id)
                .ExecuteDeleteAsync();
            await CleanupSqlServerAuditOutboxAsync(cleanup, resource.Id);
        }
    }

    [VenueSqlServerFact]
    public async Task Unit_of_work_commit_rolls_back_and_discards_audit_after_request_cancellation()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resource = NewSqlServerResource(tenantId);
        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await InitializeOutboxTablesAsync(connectionString, tenantId, actorId);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            {
                using var unitOfWork = new UnitOfWork(context);
                await unitOfWork.BeginTransactionAsync();
                context.SchedulableResources.Add(resource);
                await unitOfWork.SaveChangesAsync();
                Assert.Single(context.OutboxMessages.Local);

                using var cancellation = new CancellationTokenSource();
                cancellation.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    unitOfWork.CommitTransactionAsync(cancellation.Token)
                );

                Assert.Empty(context.OutboxMessages.Local);
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.False(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == resource.Id)
            );
            Assert.Empty(
                await verification
                    .OutboxMessages.AsNoTracking()
                    .Where(message =>
                        message.Type
                            == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                        && message.Content.Contains(resource.Id.ToString())
                    )
                    .ToListAsync()
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resource.Id)
                .ExecuteDeleteAsync();
            await CleanupSqlServerAuditOutboxAsync(cleanup, resource.Id);
        }
    }

    [VenueSqlServerFact]
    public async Task Unit_of_work_execution_strategy_rolls_back_and_discards_audit_after_cancellation()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resource = NewSqlServerResource(tenantId);
        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await InitializeOutboxTablesAsync(connectionString, tenantId, actorId);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            {
                using var unitOfWork = new UnitOfWork(context);
                using var cancellation = new CancellationTokenSource();

                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    unitOfWork.ExecuteInTransactionAsync(
                        async token =>
                        {
                            context.SchedulableResources.Add(resource);
                            await unitOfWork.SaveChangesAsync(token);
                            Assert.Single(context.OutboxMessages.Local);
                            cancellation.Cancel();
                            throw new OperationCanceledException(cancellation.Token);
                        },
                        cancellation.Token
                    )
                );

                Assert.Empty(context.OutboxMessages.Local);
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.False(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == resource.Id)
            );
            Assert.Empty(
                await verification
                    .OutboxMessages.AsNoTracking()
                    .Where(message =>
                        message.Type
                            == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                        && message.Content.Contains(resource.Id.ToString())
                    )
                    .ToListAsync()
            );
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resource.Id)
                .ExecuteDeleteAsync();
            await CleanupSqlServerAuditOutboxAsync(cleanup, resource.Id);
        }
    }

    [VenueSqlServerFact]
    public async Task Failed_save_retry_after_explicit_transaction_commit_persists_one_audit_event()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var committedResource = NewSqlServerResource(tenantId);
        var retriedResource = NewSqlServerResource(tenantId);
        retriedResource.Name = $"Synthetic retry after transaction commit {Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();
        await InitializeOutboxTablesAsync(connectionString, tenantId, actorId);

        await using var services = new ServiceCollection().BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            services.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var failRetryOnce = new FailNamedResourceOnceInterceptor(retriedResource.Name);
        var pendingEventId = Guid.Empty;

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor,
                    failRetryOnce
                )
            )
            {
                await using (var transaction = await context.Database.BeginTransactionAsync())
                {
                    context.SchedulableResources.Add(committedResource);
                    await context.SaveChangesAsync();

                    context.SchedulableResources.Add(retriedResource);
                    await Assert.ThrowsAsync<InvalidOperationException>(() =>
                        context.SaveChangesAsync()
                    );
                    pendingEventId = context
                        .Set<OutboxMessage>()
                        .Local.Single(message =>
                            message.Content.Contains(
                                retriedResource.Id.ToString(),
                                StringComparison.Ordinal
                            )
                        )
                        .Id;

                    await transaction.CommitAsync();
                }

                await context.SaveChangesAsync();
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.True(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == committedResource.Id)
            );
            Assert.True(
                await verification
                    .SchedulableResources.IgnoreQueryFilters()
                    .AnyAsync(row => row.TenantId == tenantId && row.Id == retriedResource.Id)
            );
            var messages = await verification
                .OutboxMessages.AsNoTracking()
                .Where(message =>
                    message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                )
                .ToListAsync();
            Assert.Equal(2, messages.Count);
            var payloads = messages
                .Select(message =>
                    JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                        message.Content,
                        OutboxJsonOptions
                    )
                )
                .Where(auditEvent => auditEvent is not null)
                .Cast<EntityChangeAuditCommittedEvent>()
                .ToArray();
            Assert.Single(payloads, auditEvent =>
                auditEvent.AuditLog.EntityId == committedResource.Id.ToString()
            );
            var retryEvent = Assert.Single(payloads, auditEvent =>
                auditEvent.AuditLog.EntityId == retriedResource.Id.ToString()
            );
            Assert.Equal(pendingEventId, retryEvent.EventId);
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup
                .SchedulableResources.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId
                    && (row.Id == committedResource.Id || row.Id == retriedResource.Id)
                )
                .ExecuteDeleteAsync();
            await CleanupSqlServerAuditOutboxAsync(
                cleanup,
                committedResource.Id,
                retriedResource.Id
            );
        }
    }

    [VenueSqlServerFact]
    public async Task Create_draft_same_key_concurrency_and_payload_conflict_are_atomic()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var key = $"sqlserver-draft-{Guid.NewGuid():N}";

        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (var seed = CreateContext(connectionString, tenantId, actorId))
            {
                seed.SchedulableResources.Add(
                    new SchedulableResource
                    {
                        Id = resourceId,
                        TenantId = tenantId,
                        FacilityResourceProfileId = Guid.NewGuid(),
                        Name = "Synthetic SQL Server booking-key resource",
                        PublicationStatus = PublicationStatus.Published,
                    }
                );
                await seed.SaveChangesAsync();
            }

            var saveBarrier = new TwoSaveBarrierInterceptor();
            var command = new CreateBookingDraftCommand(
                "encrypted-resource",
                "encrypted-contact",
                null,
                null,
                new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc),
                1,
                key
            );
            var results = await Task.WhenAll(
                ExecuteDraftAsync(
                    connectionString,
                    tenantId,
                    actorId,
                    resourceId,
                    contactId,
                    command,
                    saveBarrier
                ),
                ExecuteDraftAsync(
                    connectionString,
                    tenantId,
                    actorId,
                    resourceId,
                    contactId,
                    command,
                    saveBarrier
                )
            );

            Assert.All(results, result =>
                Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null)
            );
            Assert.Equal(results[0].Value, results[1].Value);

            await using (var verification = CreateContext(connectionString, tenantId, actorId))
            {
                var reservations = await verification
                    .Reservations.AsNoTracking()
                    .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                    .ToListAsync();
                var reservation = Assert.Single(reservations);
                Assert.Single(
                    await verification
                        .BookingStatusHistories.AsNoTracking()
                        .Where(row =>
                            row.TenantId == tenantId
                            && row.ReservationId == reservation.Id
                            && row.TransitionCode == "T01"
                        )
                        .ToListAsync()
                );
                Assert.Single(
                    await verification
                        .BookingIdempotencyRecords.AsNoTracking()
                        .Where(row =>
                            row.TenantId == tenantId
                            && row.OperationName == "ResourceSchedulingBooking.CreateBookingDraft"
                            && row.Key == key
                        )
                        .ToListAsync()
                );
            }

            var conflict = await ExecuteDraftAsync(
                connectionString,
                tenantId,
                actorId,
                resourceId,
                contactId,
                command with
                {
                    Quantity = 2,
                }
            );
            Assert.False(conflict.IsSuccess);
            Assert.Equal(ErrorCodes.OperationConflict, conflict.Error.Code);
        }
        finally
        {
            await RemoveDraftRowsAsync(connectionString, tenantId, resourceId, key);
        }
    }

    private static async Task<Core.Application.Common.Result<string>> ExecuteDraftAsync(
        string connectionString,
        Guid tenantId,
        Guid actorId,
        Guid resourceId,
        Guid contactId,
        CreateBookingDraftCommand command,
        IInterceptor? interceptor = null
    )
    {
        await using var context = CreateContext(
            connectionString,
            tenantId,
            actorId,
            interceptor is null ? [] : [interceptor]
        );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        currentUser.HasPermission("reservations.create").Returns(true);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("encrypted-resource").Returns(resourceId);
        ids.TryDecrypt("encrypted-contact").Returns(contactId);
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("D"));

        var contactReader = Substitute.For<IContactReader>();
        contactReader
            .GetByIdAsync(tenantId, contactId, Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(new ContactSummary(contactId, tenantId, "Synthetic SQL Server customer"))
            );
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

        var handler = new CreateBookingDraftCommandHandler(
            new ReservationRepository(context),
            new SchedulableResourceRepository(context),
            new BookingStatusHistoryRepository(context),
            contactReader,
            ids,
            new VenueUnitOfWork(context),
            localizer,
            currentUser,
            VenueOperationalScopeGuardTestDouble.Allow(),
            featureChecker,
            new BookingIdempotencyRecordRepository(context)
        );
        return await handler.Handle(command, CancellationToken.None);
    }

    private static async Task RemoveDraftRowsAsync(
        string connectionString,
        Guid tenantId,
        Guid resourceId,
        string key
    )
    {
        await using var context = CreateContext(connectionString, tenantId, Guid.NewGuid());
        var reservationIds = await context
            .Reservations.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
            .Select(row => row.Id)
            .ToListAsync();
        await context
            .BookingIdempotencyRecords.IgnoreQueryFilters()
            .Where(row =>
                row.TenantId == tenantId
                && row.OperationName == "ResourceSchedulingBooking.CreateBookingDraft"
                && row.Key == key
            )
            .ExecuteDeleteAsync();
        await context
            .BookingStatusHistories.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && reservationIds.Contains(row.ReservationId))
            .ExecuteDeleteAsync();
        await context
            .Reservations.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && reservationIds.Contains(row.Id))
            .ExecuteDeleteAsync();
        await context
            .SchedulableResources.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == resourceId)
            .ExecuteDeleteAsync();
    }

    private static SchedulableResource NewSqlServerResource(Guid tenantId) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FacilityResourceProfileId = Guid.NewGuid(),
            Name = "Synthetic SQL Server transaction audit resource",
        };

    private sealed record SqlServerOutboxRedactionEvent(string Payload) : DomainEvent;

    private sealed class SqlServerFailingDomainEventPublisher(string sensitiveSentinel)
        : IDomainEventPublisher
    {
        public async Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken ct = default)
            where TEvent : IDomainEvent =>
            await Task.FromException(
                new TimeoutException($"Synthetic delivery failure {sensitiveSentinel}.")
            );

        public Task PublishAllAsync(
            IEnumerable<IDomainEvent> domainEvents,
            CancellationToken ct = default
        ) => throw new NotSupportedException();
    }

    private sealed class SqlServerOutboxFailureLogger
        : Microsoft.Extensions.Logging.ILogger<OutboxProcessorJob>
    {
        public List<string> Entries { get; } = [];
        public List<Exception?> Exceptions { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

        public void Log<TState>(
            Microsoft.Extensions.Logging.LogLevel logLevel,
            Microsoft.Extensions.Logging.EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            Entries.Add(formatter(state, exception));
            Exceptions.Add(exception);
        }
    }

    private static async Task InitializeOutboxTablesAsync(
        string connectionString,
        Guid tenantId,
        Guid actorId
    )
    {
        var services = new ServiceCollection();
        services.AddScoped<SqlServerVenueDbContext>(_ =>
            CreateContext(connectionString, tenantId, actorId)
        );
        using var provider = services.BuildServiceProvider();
        var initializer = new OutboxTableInitializer(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new OutboxContextRegistry([
                new OutboxContextRegistration(typeof(SqlServerVenueDbContext)),
            ]),
            NullLogger<OutboxTableInitializer>.Instance
        );
        await initializer.StartAsync(CancellationToken.None);
    }

    private static async Task CleanupSqlServerAuditOutboxAsync(
        SqlServerVenueDbContext context,
        params Guid[] entityIds
    )
    {
        var entityIdSet = entityIds.Select(id => id.ToString()).ToHashSet(StringComparer.Ordinal);
        var candidates = await context
            .OutboxMessages.AsNoTracking()
            .Where(message =>
                message.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
            )
            .ToListAsync();
        var messageIds = candidates
            .Where(message =>
            {
                var auditEvent = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                    message.Content,
                    OutboxJsonOptions
                );
                return auditEvent is not null
                    && entityIdSet.Contains(auditEvent.AuditLog.EntityId ?? string.Empty);
            })
            .Select(message => message.Id)
            .ToArray();
        if (messageIds.Length > 0)
            await context
                .OutboxMessages.Where(message => messageIds.Contains(message.Id))
                .ExecuteDeleteAsync();
    }

    private sealed class SqlServerTwoSaveBarrierInterceptor : SaveChangesInterceptor
    {
        private int _arrivals;
        private readonly TaskCompletionSource _bothArrived = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        public bool BothArrived => _bothArrived.Task.IsCompletedSuccessfully;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (Interlocked.Increment(ref _arrivals) == 2)
                _bothArrived.TrySetResult();

            await _bothArrived.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private static SqlServerVenueDbContext CreateContext(
        string connectionString,
        Guid tenantId,
        Guid actorId,
        params IInterceptor[] interceptors
    )
    {
        var optionsBuilder = new DbContextOptionsBuilder<SqlServerVenueDbContext>().UseSqlServer(
            connectionString,
            provider =>
                provider.MigrationsAssembly(typeof(SqlServerVenueDbContext).Assembly.GetName().Name)
        );
        if (interceptors.Length > 0)
            optionsBuilder.AddInterceptors(interceptors);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        return new SqlServerVenueDbContext(
            optionsBuilder.Options,
            new DatabaseOptions
            {
                Mode = "Multi",
                Provider = "SqlServer",
                ConnectionString = connectionString,
                EnableRetryOnFailure = false,
            },
            currentUser
        );
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"Set {ConnectionVariable} to the approved disposable LocalDB database."
            );
        var builder = new SqlConnectionStringBuilder(connectionString);
        if (
            !builder.DataSource.Contains("(localdb)", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(builder.InitialCatalog, ApprovedDatabase, StringComparison.Ordinal)
            || !builder.IntegratedSecurity
        )
        {
            throw new InvalidOperationException(
                $"{ConnectionVariable} requires LocalDB, integrated security, and database {ApprovedDatabase}."
            );
        }

        return connectionString;
    }

    private sealed class FailNamedResourceOnceInterceptor(string resourceName)
        : SaveChangesInterceptor
    {
        private int _hasFailed;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var shouldFail =
                eventData
                    .Context?.ChangeTracker.Entries<SchedulableResource>()
                    .Any(entry =>
                        entry.State == EntityState.Added && entry.Entity.Name == resourceName
                    ) == true;

            if (shouldFail && Interlocked.Exchange(ref _hasFailed, 1) == 0)
                throw new InvalidOperationException("Synthetic persistence failure.");

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class TwoSaveBarrierInterceptor : SaveChangesInterceptor
    {
        private int _arrivals;
        private readonly TaskCompletionSource _bothArrived = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (Interlocked.Increment(ref _arrivals) == 2)
                _bothArrived.TrySetResult();
            await _bothArrived.Task.WaitAsync(cancellationToken);
            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}

public sealed class VenueSqlServerFactAttribute : FactAttribute
{
    public VenueSqlServerFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(VenueSqlServerAcceptanceTests.ConnectionVariable)
            )
        )
        {
            Skip =
                "Requires the explicitly configured disposable Venue SQL Server LocalDB database.";
        }
    }
}

internal sealed class ReservationCompareAndSwapBarrierInterceptor : DbCommandInterceptor
{
    private readonly TaskCompletionSource _bothUpdatesReached = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );
    private int _arrivals;

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        var isReservationUpdate =
            command.CommandText.Contains("UPDATE", StringComparison.OrdinalIgnoreCase)
            && command.CommandText.Contains("Reservations", StringComparison.OrdinalIgnoreCase);

        if (isReservationUpdate)
        {
            if (Interlocked.Increment(ref _arrivals) == 2)
                _bothUpdatesReached.TrySetResult();

            await _bothUpdatesReached.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
        }

        return result;
    }
}
