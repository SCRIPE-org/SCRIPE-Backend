using Core.Application.Abstractions;
using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute.ExceptionExtensions;
using Venue.Domain.Interfaces;
using Venue.Infrastructure;
using Venue.Infrastructure.BackgroundJobs;

namespace Venue.Application.Tests.BackgroundJobs;

/// <summary>
/// VEN-11B.2. The sweep that makes booking quota self-healing.
///
/// This job is what turns two deliberate design decisions from being liabilities into being
/// acceptable: T06 confirms quota AFTER its transaction commits and only logs on failure
/// (VEN-11A.3), and <c>Used</c> has no reset step of its own — it is re-anchored by reconciliation
/// (VEN-11B.1). Both are safe only because a sweep eventually recomputes the truth.
///
/// Module boundary: the job lives in ResourceSchedulingBooking because RSB owns the source data
/// (booking history and holds), and pushes its counts through <c>IQuotaCounterService</c> — the same
/// direction <c>BookingHoldExpiryJob</c> already travels. Entitlements' DbContext is never touched
/// from here.
/// </summary>
public sealed class BookingQuotaReconciliationJobTests
{
    private readonly IBookingStatusHistoryRepository _historyRepository =
        Substitute.For<IBookingStatusHistoryRepository>();
    private readonly IBookingHoldRepository _holdRepository =
        Substitute.For<IBookingHoldRepository>();
    private readonly IQuotaCounterService _quotaCounterService =
        Substitute.For<IQuotaCounterService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly ILogger<BookingQuotaReconciliationJob> _logger = Substitute.For<
        ILogger<BookingQuotaReconciliationJob>
    >();
    private readonly BookingQuotaReconciliationJob _job;

    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    private static readonly DateTime Now = new(2026, 3, 17, 14, 32, 11, DateTimeKind.Utc);
    private static readonly DateTime PeriodStart = new(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime PeriodEnd = new(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);

    public BookingQuotaReconciliationJobTests()
    {
        _clock.UtcNow.Returns(Now);

        _historyRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _tenantA });
        _holdRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid>());

        _historyRepository
            .CountTransitionsForTenantAsync(
                Arg.Any<Guid>(),
                "T06",
                PeriodStart,
                PeriodEnd,
                Arg.Any<CancellationToken>()
            )
            .Returns(0);
        _holdRepository
            .CountActiveForTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(0);

        _quotaCounterService
            .ReconcileAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _job = new BookingQuotaReconciliationJob(
            _historyRepository,
            _holdRepository,
            _quotaCounterService,
            _clock,
            _logger
        );
    }

    // ─────────────────── period calculation ───────────────────

    [Fact]
    public async Task ComputesTheCurrentUtcCalendarMonth_AsAHalfOpenWindow()
    {
        await _job.ExecuteAsync(CancellationToken.None);

        await _historyRepository
            .Received()
            .CountTransitionsForTenantAsync(
                _tenantA,
                "T06",
                PeriodStart,
                PeriodEnd,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task AnchorsReconciliationToTheMonthStart_NotTheCurrentInstant()
    {
        // The anchor stored on the counter must be the period boundary. Writing "now" would make
        // every sweep look like a new period to the next one, defeating the roll-forward guard.
        await _job.ExecuteAsync(CancellationToken.None);

        await _quotaCounterService
            .Received()
            .ReconcileAsync(
                _tenantA,
                QuotaResourceTypes.Reservation,
                Arg.Any<int>(),
                Arg.Any<int>(),
                PeriodStart,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task HandlesDecemberRollover_IntoTheFollowingYear()
    {
        _clock.UtcNow.Returns(new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc));
        var decStart = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var janStart = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await _job.ExecuteAsync(CancellationToken.None);

        await _quotaCounterService
            .Received()
            .ReconcileAsync(
                _tenantA,
                QuotaResourceTypes.Reservation,
                Arg.Any<int>(),
                Arg.Any<int>(),
                decStart,
                Arg.Any<CancellationToken>()
            );
    }

    // ─────────────────── counts pushed ───────────────────

    [Fact]
    public async Task PushesBothCounts_ForEachTenant()
    {
        // Models a skewed counter: whatever the counter currently holds, the sweep pushes the
        // authoritative pair. Convergence of the counter itself is proven by
        // QuotaReconciliationTests in the Entitlements suite; this asserts the inputs are right.
        _historyRepository
            .CountTransitionsForTenantAsync(
                _tenantA,
                "T06",
                PeriodStart,
                PeriodEnd,
                Arg.Any<CancellationToken>()
            )
            .Returns(42);
        _holdRepository
            .CountActiveForTenantAsync(_tenantA, Arg.Any<CancellationToken>())
            .Returns(3);

        await _job.ExecuteAsync(CancellationToken.None);

        await _quotaCounterService
            .Received(1)
            .ReconcileAsync(
                _tenantA,
                QuotaResourceTypes.Reservation,
                42,
                3,
                PeriodStart,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RepairsAConfirmWhoseQuotaCallFailed()
    {
        // The VEN-11A.3 recovery path. That handler commits the booking, then confirms quota outside
        // the transaction and only logs on failure — leaving Reserved one too high and Used one too
        // low. The sweep recomputes both from source and repairs it without any retry bookkeeping.
        _historyRepository
            .CountTransitionsForTenantAsync(
                _tenantA,
                "T06",
                PeriodStart,
                PeriodEnd,
                Arg.Any<CancellationToken>()
            )
            .Returns(11); // the confirmation IS in history
        _holdRepository
            .CountActiveForTenantAsync(_tenantA, Arg.Any<CancellationToken>())
            .Returns(0); // its hold IS converted

        await _job.ExecuteAsync(CancellationToken.None);

        await _quotaCounterService
            .Received(1)
            .ReconcileAsync(
                _tenantA,
                QuotaResourceTypes.Reservation,
                11,
                0,
                PeriodStart,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RepeatedSweeps_AreIdempotent()
    {
        _historyRepository
            .CountTransitionsForTenantAsync(
                _tenantA,
                "T06",
                PeriodStart,
                PeriodEnd,
                Arg.Any<CancellationToken>()
            )
            .Returns(7);
        _holdRepository
            .CountActiveForTenantAsync(_tenantA, Arg.Any<CancellationToken>())
            .Returns(1);

        await _job.ExecuteAsync(CancellationToken.None);
        await _job.ExecuteAsync(CancellationToken.None);

        await _quotaCounterService
            .Received(2)
            .ReconcileAsync(
                _tenantA,
                QuotaResourceTypes.Reservation,
                7,
                1,
                PeriodStart,
                Arg.Any<CancellationToken>()
            );
    }

    // ─────────────────── tenant enumeration ───────────────────

    [Fact]
    public async Task UnionsTenantsFromBothSources_WithoutDuplicating()
    {
        // A tenant may have confirmations, open holds, or both. Either alone is reason to reconcile;
        // having both must not cause two sweeps of the same counter.
        _historyRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _tenantA, _tenantB });
        _holdRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _tenantB });

        await _job.ExecuteAsync(CancellationToken.None);

        await _quotaCounterService
            .Received(1)
            .ReconcileAsync(
                _tenantA,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _quotaCounterService
            .Received(1)
            .ReconcileAsync(
                _tenantB,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ReconcilesTenantsWithHoldsButNoConfirmations()
    {
        _historyRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid>());
        _holdRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _tenantB });
        _holdRepository
            .CountActiveForTenantAsync(_tenantB, Arg.Any<CancellationToken>())
            .Returns(2);

        await _job.ExecuteAsync(CancellationToken.None);

        await _quotaCounterService
            .Received(1)
            .ReconcileAsync(
                _tenantB,
                QuotaResourceTypes.Reservation,
                0,
                2,
                PeriodStart,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task DoesNothing_WhenNoTenantHasActivity()
    {
        _historyRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid>());
        _holdRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid>());

        await _job.ExecuteAsync(CancellationToken.None);

        await _quotaCounterService
            .DidNotReceive()
            .ReconcileAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    // ─────────────────── failure isolation ───────────────────

    [Fact]
    public async Task OneTenantsFailure_DoesNotAbortTheSweep()
    {
        // A batch job that dies on the first bad tenant leaves every later tenant unreconciled, and
        // does so silently until someone reads the logs. Each tenant is its own unit of failure.
        _historyRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _tenantA, _tenantB });
        _historyRepository
            .CountTransitionsForTenantAsync(
                _tenantA,
                "T06",
                PeriodStart,
                PeriodEnd,
                Arg.Any<CancellationToken>()
            )
            .Throws(new InvalidOperationException("history read failed"));
        _holdRepository
            .CountActiveForTenantAsync(_tenantB, Arg.Any<CancellationToken>())
            .Returns(4);

        await _job.Invoking(j => j.ExecuteAsync(CancellationToken.None)).Should().NotThrowAsync();

        await _quotaCounterService
            .Received(1)
            .ReconcileAsync(
                _tenantB,
                QuotaResourceTypes.Reservation,
                0,
                4,
                PeriodStart,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ReconcileFailure_ForOneTenant_DoesNotAbortTheSweep()
    {
        _historyRepository
            .GetDistinctTenantIdsWithActivityAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { _tenantA, _tenantB });
        _quotaCounterService
            .ReconcileAsync(
                _tenantA,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Throws(new InvalidOperationException("counter store unavailable"));

        await _job.Invoking(j => j.ExecuteAsync(CancellationToken.None)).Should().NotThrowAsync();

        await _quotaCounterService
            .Received(1)
            .ReconcileAsync(
                _tenantB,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LogsAnError_WhenATenantFails()
    {
        _historyRepository
            .CountTransitionsForTenantAsync(
                _tenantA,
                "T06",
                PeriodStart,
                PeriodEnd,
                Arg.Any<CancellationToken>()
            )
            .Throws(new InvalidOperationException("history read failed"));

        await _job.ExecuteAsync(CancellationToken.None);

        _logger
            .ReceivedWithAnyArgs()
            .Log<object>(LogLevel.Error, default, default!, default, default!);
    }

    [Fact]
    public async Task LogsASummary_AfterTheSweep()
    {
        await _job.ExecuteAsync(CancellationToken.None);

        _logger
            .ReceivedWithAnyArgs()
            .Log<object>(LogLevel.Information, default, default!, default, default!);
    }

    // ─────────────────── job registration contract ───────────────────

    [Fact]
    public void ExposesAStableJobId_FollowingTheModuleConvention()
    {
        _job.JobId.Should().Be("resource-scheduling-booking-quota-reconciliation");
    }

    [Fact]
    public void RunsHourlyByDefault()
    {
        // Hourly rather than BookingHoldExpiryJob's every-minute: that job races a 15-minute hold
        // expiry, whereas this one repairs drift that only appears when something has already gone
        // wrong. Hourly bounds the window in which a failed T06 quota confirm leaves a stale counter,
        // without sweeping every tenant sixty times an hour for nothing.
        _job.CronExpression.Should().Be("0 * * * *");
    }

    [Fact]
    public void ModuleRegistersTheJobForBackgroundJobDiscovery()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "SqlServer",
                    ["Database:ConnectionString"] =
                        "Server=(localdb)\\MSSQLLocalDB;Database=ScripeVenueJobRegistration;Trusted_Connection=True;",
                }
            )
            .Build();
        var services = new ServiceCollection();

        services.AddVenueModule(configuration);

        services
            .Should()
            .Contain(descriptor =>
                descriptor.ServiceType == typeof(BookingQuotaReconciliationJob)
                && descriptor.Lifetime == ServiceLifetime.Scoped
            );
        services
            .Where(descriptor =>
                descriptor.ServiceType == typeof(IAutoRegisteredJob)
                && descriptor.ImplementationFactory is not null
            )
            .Should()
            .HaveCount(3, "cleanup, hold-expiry, and quota-reconciliation are discoverable");
    }
}
