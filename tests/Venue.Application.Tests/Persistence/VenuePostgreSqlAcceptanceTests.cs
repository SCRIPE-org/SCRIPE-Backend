using System.Net;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Venue.Application.Commands;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;
using Venue.Infrastructure.Persistence.Repositories;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// PostgreSQL acceptance for the Venue lifecycle transaction and durable idempotency receipt.
/// Runs only against the explicitly approved loopback scratch database.
/// </summary>
public sealed class VenuePostgreSqlAcceptanceTests
{
    public const string ConnectionVariable = "SCRIPE_VENUE_POSTGRESQL_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_VENUE_TEST";
    private const string EncryptedReservationId = "venue-postgresql-acceptance-reservation";

    [VenuePostgreSqlFact]
    public async Task Create_draft_same_key_concurrency_and_payload_conflict_are_atomic()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var key = $"pg-draft-{Guid.NewGuid():N}";
        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (var seed = CreateContext(connectionString, tenantId, actorId))
            {
                seed.SchedulableResources.Add(new SchedulableResource
                {
                    Id = resourceId,
                    TenantId = tenantId,
                    FacilityResourceProfileId = Guid.NewGuid(),
                    Name = "Synthetic idempotency draft resource",
                });
                await seed.SaveChangesAsync();
            }

            var saveBarrier = new TwoSaveBarrierInterceptor();
            var command = new CreateBookingDraftCommand(
                "encrypted-resource",
                "encrypted-party",
                null,
                null,
                new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc),
                1,
                key);

            var firstTask = ExecuteDraftAsync(connectionString, tenantId, actorId, resourceId, partyId, command, saveBarrier);
            var secondTask = ExecuteDraftAsync(connectionString, tenantId, actorId, resourceId, partyId, command, saveBarrier);
            var results = await Task.WhenAll(firstTask, secondTask);

            Assert.All(results, result => Assert.True(result.IsSuccess));
            Assert.Equal(results[0].Value, results[1].Value);

            await using (var verification = CreateContext(connectionString, tenantId, actorId))
            {
                var reservations = await verification.Reservations.AsNoTracking()
                    .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
                    .ToListAsync();
                Assert.Single(reservations);
                Assert.Single(await verification.BookingStatusHistories.AsNoTracking()
                    .Where(row => row.TenantId == tenantId && row.ReservationId == reservations[0].Id && row.TransitionCode == "T01")
                    .ToListAsync());
                Assert.Single(await verification.BookingIdempotencyRecords.AsNoTracking()
                    .Where(row => row.TenantId == tenantId && row.OperationName == "ResourceSchedulingBooking.CreateBookingDraft" && row.Key == key)
                    .ToListAsync());
            }

            var changedPayload = command with { Quantity = 2 };
            var conflict = await ExecuteDraftAsync(
                connectionString, tenantId, actorId, resourceId, partyId, changedPayload);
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
        Guid partyId,
        CreateBookingDraftCommand command,
        IInterceptor? interceptor = null)
    {
        await using var context = CreateContext(
            connectionString,
            tenantId,
            actorId,
            interceptor is null ? [] : [interceptor]);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        currentUser.HasPermission("reservations.create").Returns(true);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("encrypted-resource").Returns(resourceId);
        ids.TryDecrypt("encrypted-party").Returns(partyId);
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("D"));

        var partyReader = Substitute.For<IPartyReader>();
        partyReader.GetByIdAsync(tenantId, partyId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new PartySummary(partyId, tenantId, "Synthetic customer")));

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker.GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(-1);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

        var handler = new CreateBookingDraftCommandHandler(
            new ReservationRepository(context),
            new SchedulableResourceRepository(context),
            new BookingStatusHistoryRepository(context),
            partyReader,
            ids,
            new VenueUnitOfWork(context),
            localizer,
            currentUser,
            VenueOperationalScopeGuardTestDouble.Allow(),
            featureChecker,
            new BookingIdempotencyRecordRepository(context));

        return await handler.Handle(command, CancellationToken.None);
    }

    private static async Task RemoveDraftRowsAsync(
        string connectionString,
        Guid tenantId,
        Guid resourceId,
        string key)
    {
        await using var context = CreateContext(connectionString, tenantId, Guid.NewGuid());
        var reservationIds = await context.Reservations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.ResourceId == resourceId)
            .Select(row => row.Id)
            .ToListAsync();
        await context.BookingIdempotencyRecords.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.OperationName == "ResourceSchedulingBooking.CreateBookingDraft" && row.Key == key)
            .ExecuteDeleteAsync();
        await context.BookingStatusHistories.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && reservationIds.Contains(row.ReservationId))
            .ExecuteDeleteAsync();
        await context.Reservations.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && reservationIds.Contains(row.Id))
            .ExecuteDeleteAsync();
        await context.SchedulableResources.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == resourceId)
            .ExecuteDeleteAsync();
    }

    private sealed class TwoSaveBarrierInterceptor : SaveChangesInterceptor
    {
        private int _arrivals;
        private readonly TaskCompletionSource _bothArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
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
        await using (var migrationContext = CreateContext(connectionString, Guid.NewGuid(), Guid.NewGuid()))
            await migrationContext.Database.MigrateAsync();

        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var (resourceId, reservationId) = await SeedConfirmedReservationAsync(connectionString, tenantId);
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
                var reservation = await verification.Reservations.AsNoTracking().SingleAsync(row => row.Id == reservationId);
                Assert.Equal(ReservationStatus.CheckedIn, reservation.Status);
                Assert.Single(await verification.BookingStatusHistories.AsNoTracking()
                    .Where(row => row.ReservationId == reservationId && row.TransitionCode == "T09")
                    .ToListAsync());
                Assert.Single(await verification.BookingIdempotencyRecords.AsNoTracking()
                    .Where(row => row.TenantId == tenantId && row.OperationName == "ResourceSchedulingBooking.CheckInReservation" && row.Key == key)
                    .ToListAsync());
            }

            var rollbackTenantId = Guid.NewGuid();
            var rollbackActorId = Guid.NewGuid();
            var (rollbackResourceId, rollbackReservationId) =
                await SeedConfirmedReservationAsync(connectionString, rollbackTenantId);
            try
            {
                await using (var context = CreateContext(connectionString, rollbackTenantId, rollbackActorId))
                {
                    var failingHistory = Substitute.For<IBookingStatusHistoryRepository>();
                    failingHistory.AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>())
                        .ThrowsAsync(new InvalidOperationException("synthetic history failure"));
                    var handler = CreateCheckInHandler(
                        context, rollbackTenantId, rollbackActorId, rollbackReservationId, failingHistory);

                    await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(
                        new CheckInReservationCommand(EncryptedReservationId, $"pg-rollback-{Guid.NewGuid():N}"),
                        CancellationToken.None));
                }

                await using var verification = CreateContext(connectionString, rollbackTenantId, rollbackActorId);
                var reservation = await verification.Reservations.AsNoTracking()
                    .SingleAsync(row => row.Id == rollbackReservationId);
                Assert.Equal(ReservationStatus.Confirmed, reservation.Status);
                Assert.Empty(await verification.BookingStatusHistories.AsNoTracking()
                    .Where(row => row.ReservationId == rollbackReservationId)
                    .ToListAsync());
                Assert.Empty(await verification.BookingIdempotencyRecords.IgnoreQueryFilters().AsNoTracking()
                    .Where(row => row.TenantId == rollbackTenantId)
                    .ToListAsync());
            }
            finally
            {
                await RemoveSyntheticRowsAsync(connectionString, rollbackTenantId, rollbackResourceId, rollbackReservationId);
            }
        }
        finally
        {
            await RemoveSyntheticRowsAsync(connectionString, tenantId, resourceId, reservationId);
        }
    }

    [VenuePostgreSqlFact]
    public async Task Failed_save_retry_coalesces_audit_to_the_latest_successful_snapshot()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        await using (var migrationContext = CreateContext(connectionString, tenantId, actorId))
            await migrationContext.Database.MigrateAsync();

        var auditService = Substitute.For<IAuditService>();
        var services = new ServiceCollection()
            .AddSingleton<IAuditService>(auditService)
            .BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(services.GetRequiredService<IServiceScopeFactory>());
        var failOnceInterceptor = new FailOnceBeforeSaveInterceptor();
        var resourceId = Guid.NewGuid();
        var resource = new SchedulableResource
        {
            Id = resourceId,
            TenantId = tenantId,
            FacilityResourceProfileId = Guid.NewGuid(),
            Name = "synthetic initial value",
        };

        try
        {
            await using (var context = CreateContext(
                             connectionString,
                             tenantId,
                             actorId,
                             auditInterceptor,
                             failOnceInterceptor))
            {
                context.SchedulableResources.Add(resource);
                await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());
                await auditService.DidNotReceiveWithAnyArgs().LogEntityChangeAsync(
                    default!, default!, default, default, default, default, default);

                resource.Name = "synthetic retry final value";
                await context.SaveChangesAsync();
            }

            var auditCalls = auditService.ReceivedCalls()
                .Where(call => call.GetMethodInfo().Name == nameof(IAuditService.LogEntityChangeAsync))
                .ToArray();
            Assert.Single(auditCalls);
            var auditArguments = auditCalls[0].GetArguments();
            Assert.Equal(AuditEventTypes.Create, auditArguments[0]);
            Assert.Equal(nameof(SchedulableResource), auditArguments[1]);
            Assert.Equal(resourceId.ToString(), auditArguments[2]);
            Assert.Contains("synthetic retry final value", Assert.IsType<string>(auditArguments[4]), StringComparison.Ordinal);

            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.Equal("synthetic retry final value", (await verification.SchedulableResources.AsNoTracking()
                .SingleAsync(row => row.Id == resourceId)).Name);
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup.SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == resourceId)
                .ExecuteDeleteAsync();
            await services.DisposeAsync();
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

        var auditService = Substitute.For<IAuditService>();
        var services = new ServiceCollection().AddSingleton<IAuditService>(auditService).BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(services.GetRequiredService<IServiceScopeFactory>());
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var committedResource = NewResource(tenantId);
        var rolledBackResource = NewResource(tenantId);

        try
        {
            await using (var context = CreateContext(
                             connectionString, tenantId, actorId, auditInterceptor, transactionInterceptor))
            {
                await using (var transaction = await context.Database.BeginTransactionAsync())
                {
                    context.SchedulableResources.Add(committedResource);
                    await context.SaveChangesAsync();
                    Assert.Equal(0, AuditCallCount(auditService));
                    await transaction.CommitAsync();
                    Assert.Equal(1, AuditCallCount(auditService));
                }

                await using (var transaction = await context.Database.BeginTransactionAsync())
                {
                    context.SchedulableResources.Add(rolledBackResource);
                    await context.SaveChangesAsync();
                    Assert.Equal(1, AuditCallCount(auditService));
                    await transaction.RollbackAsync();
                }
            }

            Assert.Equal(1, AuditCallCount(auditService));
            await using var verification = CreateContext(connectionString, tenantId, actorId);
            Assert.True(await verification.SchedulableResources.IgnoreQueryFilters()
                .AnyAsync(row => row.TenantId == tenantId && row.Id == committedResource.Id));
            Assert.False(await verification.SchedulableResources.IgnoreQueryFilters()
                .AnyAsync(row => row.TenantId == tenantId && row.Id == rolledBackResource.Id));
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId, actorId);
            await cleanup.SchedulableResources.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId &&
                              (row.Id == committedResource.Id || row.Id == rolledBackResource.Id))
                .ExecuteDeleteAsync();
            await services.DisposeAsync();
        }
    }

    private static SchedulableResource NewResource(Guid tenantId) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = tenantId,
        FacilityResourceProfileId = Guid.NewGuid(),
        Name = $"Synthetic transaction audit {Guid.NewGuid():N}",
    };

    private static int AuditCallCount(IAuditService auditService) => auditService.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == nameof(IAuditService.LogEntityChangeAsync))
        .Count();

    private static CheckInReservationCommandHandler CreateCheckInHandler(
        VenueDbContext context,
        Guid tenantId,
        Guid actorId,
        Guid reservationId,
        IBookingStatusHistoryRepository? history = null)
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
            VenueOperationalScopeGuardTestDouble.Allow());
    }

    private static async Task<(Guid ResourceId, Guid ReservationId)> SeedConfirmedReservationAsync(
        string connectionString,
        Guid tenantId)
    {
        var resourceId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        await using var context = CreateContext(connectionString, tenantId, Guid.NewGuid());
        context.SchedulableResources.Add(new SchedulableResource
        {
            Id = resourceId,
            TenantId = tenantId,
            FacilityResourceProfileId = Guid.NewGuid(),
            Name = "Synthetic Venue PostgreSQL resource",
            PublicationStatus = PublicationStatus.Published,
        });

        var reservation = new Reservation
        {
            Id = reservationId,
            TenantId = tenantId,
            ReservationNumber = $"PG-{Guid.NewGuid():N}"[..20],
            ResourceId = resourceId,
            RequestedStartUtc = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc),
            Quantity = 1,
            CustomerPartyId = Guid.NewGuid(),
            BookerPartyId = Guid.NewGuid(),
            PayerPartyId = Guid.NewGuid(),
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
        Guid reservationId)
    {
        await using var context = CreateContext(connectionString, tenantId, Guid.NewGuid());
        await context.BookingIdempotencyRecords.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.OperationName == "ResourceSchedulingBooking.CheckInReservation")
            .ExecuteDeleteAsync();
        await context.BookingStatusHistories.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.ReservationId == reservationId)
            .ExecuteDeleteAsync();
        await context.Reservations.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == reservationId)
            .ExecuteDeleteAsync();
        await context.SchedulableResources.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Id == resourceId)
            .ExecuteDeleteAsync();
    }

    private static PostgreSqlVenueDbContext CreateContext(
        string connectionString,
        Guid tenantId,
        Guid actorId,
        params IInterceptor[] interceptors)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlVenueDbContext>()
            .UseNpgsql(connectionString, provider =>
                provider.MigrationsAssembly(typeof(PostgreSqlVenueDbContext).Assembly.GetName().Name));
        if (interceptors.Length > 0)
            optionsBuilder.AddInterceptors(interceptors);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        return new PostgreSqlVenueDbContext(optionsBuilder.Options, new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        }, currentUser);
    }

    private sealed class FailOnceBeforeSaveInterceptor : SaveChangesInterceptor
    {
        private int _shouldFail = 1;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _shouldFail, 0) == 1)
                throw new InvalidOperationException("synthetic failure before database commit");

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private static string RequireApprovedConnection()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException($"Set {ConnectionVariable} to the approved disposable PostgreSQL scratch database.");

        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback = string.Equals(builder.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                         (IPAddress.TryParse(builder.Host, out var address) && IPAddress.IsLoopback(address));
        if (!isLoopback || !string.Equals(builder.Database, ApprovedDatabase, StringComparison.Ordinal))
            throw new InvalidOperationException("Venue acceptance requires the exact approved loopback scratch database.");

        return connectionString;
    }
}

public sealed class VenuePostgreSqlFactAttribute : FactAttribute
{
    public VenuePostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(VenuePostgreSqlAcceptanceTests.ConnectionVariable)))
            Skip = $"Set {VenuePostgreSqlAcceptanceTests.ConnectionVariable} to run against the approved disposable PostgreSQL database.";
    }
}
