using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;
using Venue.Domain.Entities;
using Venue.Infrastructure.Persistence;
using Venue.Infrastructure.Persistence.Repositories;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// VEN-11A.1. A real relational database for <see cref="ReservationRepository"/>.
///
/// Everything else in this test project substitutes <c>IReservationRepository</c>, which is precisely
/// why the capacity predicate's defect was invisible: a mock returns whatever the test hands it, so
/// the one thing never exercised is the <c>WHERE</c> clause that decides which reservations count as
/// competing allocations. That clause is the only place the capacity limit is enforced.
///
/// SQLite is used the same way <c>QuotaCounterTestHarness</c> uses it for Entitlements: shared-cache
/// in-memory, one connection held open for the harness's lifetime (SQLite discards an in-memory
/// database when its last connection closes).
/// </summary>
public sealed class ReservationRepositoryTestHarness : IAsyncDisposable
{
    private readonly SqliteConnection _keepAlive;
    private readonly string _connectionString;

    public ReservationRepositoryTestHarness()
    {
        _connectionString = $"Data Source=file:rsb-{Guid.NewGuid():N}?mode=memory&cache=shared";
        _keepAlive = new SqliteConnection(_connectionString);
        _keepAlive.Open();

        using var ctx = CreateContext(Guid.Empty);
        ctx.Database.EnsureCreated();
    }

    /// <summary>
    /// A context scoped to <paramref name="tenantId"/>. The tenant is mandatory: BaseDbContext
    /// applies a global <c>e.TenantId == CurrentTenantId</c> filter, so a context without an
    /// ICurrentUser sees only null-tenant rows. Satisfied rather than bypassed — the repository under
    /// test runs behind this same fence in production.
    /// </summary>
    public VenueDbContext CreateContext(Guid tenantId, params IInterceptor[] interceptors)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TestSqliteVenueDbContext>().UseSqlite(
            _connectionString
        );
        if (interceptors.Length > 0)
            optionsBuilder.AddInterceptors(interceptors);

        var options = optionsBuilder.Options;

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);

        // SQLite is not one of BaseDbContext's known providers, so DetectProvider falls back to this
        // value. PostgreSql because it is the primary deployment target. TestSqliteVenueDbContext provides
        // test-safe rowversion defaults for SQLite in-memory execution.
        return new TestSqliteVenueDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql" },
            currentUser
        );
    }

    private sealed class TestSqliteVenueDbContext(
        DbContextOptions<TestSqliteVenueDbContext> options,
        DatabaseOptions dbOptions,
        ICurrentUser currentUser
    ) : VenueDbContext(options, dbOptions, currentUser)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            foreach (var entity in modelBuilder.Model.GetEntityTypes())
            {
                var rowVersionProp = entity.FindProperty("RowVersion");
                if (rowVersionProp != null && rowVersionProp.ClrType == typeof(byte[]))
                {
                    rowVersionProp.ValueGenerated = Microsoft
                        .EntityFrameworkCore
                        .Metadata
                        .ValueGenerated
                        .Never;
                    rowVersionProp.SetDefaultValue(new byte[] { 1, 0, 0, 0, 0, 0, 0, 0 });
                }
            }
        }
    }

    public ReservationRepository CreateRepository(VenueDbContext ctx) => new(ctx);

    public AvailabilityCalendarRepository CreateCalendarRepository(VenueDbContext ctx) => new(ctx);

    /// <summary>
    /// Seeds the SchedulableResource a reservation points at. Required rather than optional:
    /// Reservation.ResourceId is a real same-module FK, and SQLite enforces it — a reservation
    /// pointing at a nonexistent resource fails the insert rather than being quietly accepted.
    /// FacilityResourceProfileId is a cross-module id with no FK (AGENTS.md §6.1), so a bare Guid
    /// is correct here.
    /// </summary>
    public async Task<Guid> SeedResourceAsync(Guid tenantId, Guid? resourceId = null)
    {
        await using var ctx = CreateContext(tenantId);

        var resource = new SchedulableResource
        {
            Id = resourceId ?? Guid.NewGuid(),
            TenantId = tenantId,
            FacilityResourceProfileId = Guid.NewGuid(),
            Name = "Court 1",
            IsComposite = false,
            UnitCount = 1,
        };

        ctx.SchedulableResources.Add(resource);
        await ctx.SaveChangesAsync();
        return resource.Id;
    }

    public async Task<Guid> SeedCalendarAsync(Guid tenantId, Guid resourceId, long version = 1)
    {
        await using var ctx = CreateContext(tenantId);
        var calendar = new AvailabilityCalendar
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ResourceId = resourceId,
            TimeZoneId = "UTC",
            EffectiveFrom = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            Status = AvailabilityCalendarStatus.Active,
            Version = version,
            Windows =
            [
                new AvailabilityWindow
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ResourceId = resourceId,
                    DayOfWeek = DayOfWeek.Monday,
                    StartLocal = new TimeOnly(9, 0),
                    EndLocal = new TimeOnly(17, 0),
                },
            ],
        };
        foreach (var window in calendar.Windows)
            window.AvailabilityCalendarId = calendar.Id;

        ctx.AvailabilityCalendars.Add(calendar);
        await ctx.SaveChangesAsync();
        return calendar.Id;
    }

    public async Task<AvailabilityCalendar?> ReadCalendarAsync(Guid tenantId, Guid calendarId)
    {
        await using var ctx = CreateContext(tenantId);
        return await ctx
            .AvailabilityCalendars.AsNoTracking()
            .Include(c => c.Windows)
            .FirstOrDefaultAsync(c => c.Id == calendarId);
    }

    /// <summary>
    /// Seeds one reservation. Status is walked through <see cref="Reservation.TransitionTo"/> rather
    /// than assigned — VEN-05 made the setter private, and walking it also proves the arrangement is
    /// a state the lifecycle actually permits.
    /// </summary>
    public async Task<Guid> SeedReservationAsync(
        Guid tenantId,
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        ReservationStatus status,
        int quantity = 1,
        string? reservationNumber = null
    )
    {
        await using var ctx = CreateContext(tenantId);

        var reservation = new Reservation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationNumber = reservationNumber ?? $"RES-{Guid.NewGuid():N}"[..20],
            ResourceId = resourceId,
            RequestedStartUtc = startUtc,
            RequestedEndUtc = endUtc,
            Quantity = quantity,
            CustomerContactId = Guid.NewGuid(),
            BookerContactId = Guid.NewGuid(),
            PayerContactId = Guid.NewGuid(),
        };

        foreach (var step in PathTo(status))
        {
            reservation.TransitionTo(step);
        }

        ctx.Reservations.Add(reservation);
        await ctx.SaveChangesAsync();
        return reservation.Id;
    }

    public BookingHoldRepository CreateHoldRepository(VenueDbContext ctx) => new(ctx);

    /// <summary>
    /// Seeds a BookingHold against an existing reservation. IdempotencyKey is unique per hold — it
    /// carries a per-tenant unique index (D-09), so reusing one across seeds would fail the insert.
    /// </summary>
    public async Task<Guid> SeedHoldAsync(
        Guid tenantId,
        Guid reservationId,
        BookingHoldStatus status,
        DateTime? expiresAtUtc = null
    )
    {
        await using var ctx = CreateContext(tenantId);

        var hold = new BookingHold
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationId = reservationId,
            BookingRequestId = null,
            IdempotencyKey = $"idem-{Guid.NewGuid():N}",
            Status = status,
            ExpiresAtUtc = expiresAtUtc ?? new DateTime(2026, 3, 1, 9, 15, 0, DateTimeKind.Utc),
        };

        ctx.BookingHolds.Add(hold);
        await ctx.SaveChangesAsync();
        return hold.Id;
    }

    public BookingStatusHistoryRepository CreateHistoryRepository(VenueDbContext ctx) => new(ctx);

    /// <summary>
    /// Seeds a BookingStatusHistory row with an explicit CreatedAt. The explicit timestamp is the
    /// point: BaseDbContext stamps CreatedAt to UtcNow on insert, so a period-boundary test cannot
    /// rely on it — the row is written first and its timestamp then forced to the instant under test.
    /// </summary>
    public async Task SeedHistoryAsync(
        Guid tenantId,
        Guid reservationId,
        string transitionCode,
        DateTime createdAtUtc
    )
    {
        Guid id;
        await using (var ctx = CreateContext(tenantId))
        {
            var history = new BookingStatusHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ReservationId = reservationId,
                FromStatus = ReservationStatus.Held,
                ToStatus = ReservationStatus.Confirmed,
                TransitionCode = transitionCode,
                ActorId = Guid.NewGuid(),
                CorrelationId = Guid.NewGuid(),
            };
            ctx.BookingStatusHistories.Add(history);
            await ctx.SaveChangesAsync();
            id = history.Id;
        }

        await using (var ctx = CreateContext(tenantId))
        {
            await ctx
                .BookingStatusHistories.Where(h => h.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(h => h.CreatedAt, createdAtUtc));
        }
    }

    public async Task<BookingHold?> ReadHoldAsync(Guid tenantId, Guid holdId)
    {
        await using var ctx = CreateContext(tenantId);
        return await ctx.BookingHolds.AsNoTracking().FirstOrDefaultAsync(h => h.Id == holdId);
    }

    public async Task<Reservation?> ReadReservationAsync(Guid tenantId, Guid reservationId)
    {
        await using var ctx = CreateContext(tenantId);
        return await ctx
            .Reservations.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == reservationId);
    }

    /// <summary>Shortest legal path from Draft to <paramref name="status"/>, per Decision Register D-01.</summary>
    private static ReservationStatus[] PathTo(ReservationStatus status) =>
        status switch
        {
            ReservationStatus.Draft => [],
            ReservationStatus.Requested => [ReservationStatus.Requested],
            ReservationStatus.Held => [ReservationStatus.Held],
            ReservationStatus.PendingApproval =>
            [
                ReservationStatus.Held,
                ReservationStatus.PendingApproval,
            ],
            ReservationStatus.Confirmed => [ReservationStatus.Held, ReservationStatus.Confirmed],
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
            ReservationStatus.PartiallyFulfilled =>
            [
                ReservationStatus.Held,
                ReservationStatus.Confirmed,
                ReservationStatus.PartiallyFulfilled,
            ],
            ReservationStatus.NoShow =>
            [
                ReservationStatus.Held,
                ReservationStatus.Confirmed,
                ReservationStatus.NoShow,
            ],
            ReservationStatus.Cancelled => [ReservationStatus.Cancelled],
            ReservationStatus.Rejected => [ReservationStatus.Requested, ReservationStatus.Rejected],
            ReservationStatus.Expired => [ReservationStatus.Held, ReservationStatus.Expired],
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unmapped status."),
        };

    public async ValueTask DisposeAsync() => await _keepAlive.DisposeAsync();
}
