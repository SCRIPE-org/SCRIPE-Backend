using System.Net;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;
using Venue.Infrastructure.Persistence.Repositories;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// PostgreSQL acceptance for confirmed reservation changes and their durable replay receipts.
/// </summary>
public sealed class VenuePostgreSqlReservationChangeAcceptanceTests
{
    private const string ConnectionVariable = "SCRIPE_VENUE_POSTGRESQL_TEST";
    private const string ApprovedDevelopmentHostVariable =
        "SCRIPE_VENUE_POSTGRESQL_APPROVED_TEST_HOST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_VENUE_TEST";
    private const string ApprovedAllModulesDatabase = "SCRIPE_SHARED_SF_ALLMODULES_20261023_TEST";
    private const string ReservationToken = "venue-postgresql-reschedule-reservation";
    private const string ResourceToken = "venue-postgresql-reschedule-resource";
    private const string OperationName = "ResourceSchedulingBooking.RescheduleReservation";

    [VenuePostgreSqlFact]
    public async Task Reschedule_commits_allocation_receipt_history_and_audit_once_and_replays_same_intent()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var idempotencyKey = $"pg-reschedule-{Guid.NewGuid():N}";
        var sourceStart = new DateTime(2026, 10, 21, 9, 0, 0, DateTimeKind.Utc);
        var sourceEnd = sourceStart.AddHours(1);
        var targetStart = sourceEnd;
        var targetEnd = targetStart.AddHours(1);
        var sourceBuckets = new[] { sourceStart, sourceStart.AddMinutes(30) };
        var targetBuckets = new[] { targetStart, targetStart.AddMinutes(30) };

        await using (var migration = CreateContext(connectionString, tenantId, actorId))
            await migration.Database.MigrateAsync();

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
                        Name = "Synthetic PostgreSQL reservation reschedule resource",
                        PublicationStatus = PublicationStatus.Published,
                        Capacity = new CapacityPolicy
                        {
                            MaxConcurrentUsage = 1,
                            OverbookingAllowed = false,
                        },
                    }
                );

                var reservation = new Reservation
                {
                    Id = reservationId,
                    TenantId = tenantId,
                    ReservationNumber = $"PG-{Guid.NewGuid():N}"[..20],
                    ResourceId = resourceId,
                    RequestedStartUtc = sourceStart,
                    RequestedEndUtc = sourceEnd,
                    Quantity = 1,
                    CustomerContactId = Guid.NewGuid(),
                    BookerContactId = Guid.NewGuid(),
                    PayerContactId = Guid.NewGuid(),
                };
                reservation.TransitionTo(ReservationStatus.Held);
                reservation.TransitionTo(ReservationStatus.Confirmed);
                seed.Reservations.Add(reservation);

                foreach (var bucketStart in sourceBuckets)
                {
                    seed.ResourceCapacityBuckets.Add(
                        new ResourceCapacityBucket
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            ResourceId = resourceId,
                            BucketStartUtc = bucketStart,
                            ConsumedQuantity = 1,
                            Version = 0,
                            UpdatedAtUtc = sourceStart,
                        }
                    );
                }

                await seed.SaveChangesAsync();
            }

            await using var auditServices = new ServiceCollection().BuildServiceProvider();
            var auditInterceptor = new AuditableEntityInterceptor(
                auditServices.GetRequiredService<IServiceScopeFactory>()
            );
            var transactionInterceptor = new AuditableEntityTransactionInterceptor(
                auditInterceptor
            );

            RescheduleReservationCommandHandler CreateHandler(PostgreSqlVenueDbContext context)
            {
                var currentUser = Substitute.For<ICurrentUser>();
                currentUser.TenantId.Returns(tenantId);
                currentUser.EffectiveTenantId.Returns(tenantId);
                currentUser.Id.Returns(actorId);
                currentUser.HasPermission("reservations.reschedule").Returns(true);

                var ids = Substitute.For<IIdEncryptionService>();
                ids.TryDecrypt(ReservationToken).Returns(reservationId);
                ids.TryDecrypt(ResourceToken).Returns(resourceId);
                ids.Encrypt(reservationId).Returns(ReservationToken);

                var localizer = Substitute.For<ILocalizer>();
                localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
                localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

                var availability = Substitute.For<IAvailabilityProjectionResolver>();
                availability
                    .ResolveAsync(
                        resourceId,
                        Arg.Any<Core.Domain.Primitives.TimeInterval>(),
                        Arg.Any<CancellationToken>()
                    )
                    .Returns(call =>
                    {
                        var interval = call.Arg<Core.Domain.Primitives.TimeInterval>();
                        return Core.Application.Common.Result.Success(
                            new AvailabilityProjection(resourceId, [interval])
                        );
                    });

                return new RescheduleReservationCommandHandler(
                    new ReservationRepository(context),
                    new SchedulableResourceRepository(context),
                    new BookingIdempotencyRecordRepository(context),
                    new BookingStatusHistoryRepository(context),
                    new CapacityLedgerEntryRepository(context),
                    availability,
                    new CapacityTransferCoordinator(
                        new ReservationRepository(context),
                        new ResourceCapacityBucketRepository(context),
                        localizer
                    ),
                    ids,
                    new VenueUnitOfWork(context),
                    localizer,
                    currentUser,
                    NullLogger<RescheduleReservationCommandHandler>.Instance,
                    VenueOperationalScopeGuardTestDouble.Allow(),
                    Substitute.For<IPriceSnapshotCaptureService>()
                );
            }

            var command = new RescheduleReservationCommand(
                ReservationToken,
                ResourceToken,
                targetStart,
                targetEnd,
                IdempotencyKey: idempotencyKey,
                PriceQuoteId: null
            );

            await using (
                var writeContext = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            {
                var created = await CreateHandler(writeContext)
                    .Handle(command, CancellationToken.None);
                Assert.True(created.IsSuccess, created.IsFailure ? created.Error.Message : null);
            }

            await using (
                var replayContext = CreateContext(
                    connectionString,
                    tenantId,
                    actorId,
                    auditInterceptor,
                    transactionInterceptor
                )
            )
            {
                var replay = await CreateHandler(replayContext)
                    .Handle(command, CancellationToken.None);
                Assert.True(replay.IsSuccess, replay.IsFailure ? replay.Error.Message : null);

                var changedIntent = await CreateHandler(replayContext)
                    .Handle(
                        command with
                        {
                            RequestedStartUtc = targetStart.AddHours(1),
                            RequestedEndUtc = targetEnd.AddHours(1),
                        },
                        CancellationToken.None
                    );
                Assert.False(changedIntent.IsSuccess);
                Assert.Equal(ErrorCodes.OperationConflict, changedIntent.Error.Code);
            }

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            var persistedReservation = await verification
                .Reservations.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == reservationId);
            Assert.Equal(ReservationStatus.Confirmed, persistedReservation.Status);
            Assert.Equal(targetStart, persistedReservation.RequestedStartUtc);
            Assert.Equal(targetEnd, persistedReservation.RequestedEndUtc);

            var buckets = await verification
                .ResourceCapacityBuckets.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ResourceId == resourceId
                    && sourceBuckets.Concat(targetBuckets).Contains(row.BucketStartUtc)
                )
                .ToListAsync();
            Assert.Equal(4, buckets.Count);
            Assert.All(buckets.Where(row => sourceBuckets.Contains(row.BucketStartUtc)), row =>
                Assert.Equal(0, row.ConsumedQuantity)
            );
            Assert.All(buckets.Where(row => targetBuckets.Contains(row.BucketStartUtc)), row =>
                Assert.Equal(1, row.ConsumedQuantity)
            );

            var changeLedger = await verification
                .CapacityLedgerEntries.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ReservationId == reservationId
                    && row.Reason == CapacityLedgerEntryReason.ReservationRescheduled
                )
                .ToListAsync();
            Assert.Equal(4, changeLedger.Count);
            Assert.Equal(2, changeLedger.Count(row => row.DeltaQuantity == -1));
            Assert.Equal(2, changeLedger.Count(row => row.DeltaQuantity == 1));

            Assert.Single(
                await verification
                    .BookingIdempotencyRecords.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && row.OperationName == OperationName
                        && row.Key == idempotencyKey
                    )
                    .ToListAsync()
            );
            Assert.Single(
                await verification
                    .BookingStatusHistories.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(row =>
                        row.TenantId == tenantId
                        && row.ReservationId == reservationId
                        && row.TransitionCode == "T14"
                    )
                    .ToListAsync()
            );

            var reservationAudit = await verification
                .OutboxMessages.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(row =>
                    row.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                    && row.Content.Contains($"\"entityId\":\"{reservationId:D}\"")
                )
                .ToListAsync();
            Assert.Single(reservationAudit);
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            var auditRows = await cleanup
                .OutboxMessages.IgnoreQueryFilters()
                .Where(row =>
                    row.Type == typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                    && row.Content.Contains(reservationId.ToString("D"))
                )
                .Select(row => row.Id)
                .ToArrayAsync();
            if (auditRows.Length > 0)
                await cleanup
                    .OutboxMessages.IgnoreQueryFilters()
                    .Where(row => auditRows.Contains(row.Id))
                    .ExecuteDeleteAsync();

            await cleanup
                .BookingIdempotencyRecords.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == tenantId
                    && row.OperationName == OperationName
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
                .Where(row =>
                    row.TenantId == tenantId
                    && row.ResourceId == resourceId
                    && sourceBuckets.Concat(targetBuckets).Contains(row.BucketStartUtc)
                )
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
        var approvedHost = Environment.GetEnvironmentVariable(ApprovedDevelopmentHostVariable);
        var isAllowlistedHost =
            !string.IsNullOrWhiteSpace(approvedHost)
            && string.Equals(builder.Host, approvedHost, StringComparison.OrdinalIgnoreCase);
        var isApprovedScratch =
            string.Equals(builder.Database, ApprovedDatabase, StringComparison.Ordinal)
            || string.Equals(
                builder.Database,
                ApprovedAllModulesDatabase,
                StringComparison.Ordinal
            );
        if ((!isLoopback && !isAllowlistedHost) || !isApprovedScratch)
            throw new InvalidOperationException(
                "Venue acceptance requires the exact approved scratch database on loopback or an explicitly allowlisted development host."
            );

        return connectionString;
    }

    private static PostgreSqlVenueDbContext CreateContext(
        string connectionString,
        Guid tenantId,
        Guid actorId,
        params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors
    )
    {
        var options = new DbContextOptionsBuilder<PostgreSqlVenueDbContext>().UseNpgsql(
            connectionString,
            provider =>
                provider.MigrationsAssembly(
                    typeof(PostgreSqlVenueDbContext).Assembly.GetName().Name
                )
        );
        if (interceptors.Length > 0)
            options.AddInterceptors(interceptors);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        return new PostgreSqlVenueDbContext(
            options.Options,
            new DatabaseOptions
            {
                Mode = "Multi",
                Provider = "PostgreSql",
                ConnectionString = connectionString,
                EnableRetryOnFailure = false,
            },
            currentUser
        );
    }
}
