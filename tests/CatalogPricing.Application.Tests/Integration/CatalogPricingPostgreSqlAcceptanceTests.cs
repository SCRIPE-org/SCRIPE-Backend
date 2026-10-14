using System.Net;
using CatalogPricing.Application.Services;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence;
using CatalogPricing.Infrastructure.Persistence.Repositories;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using TestCommon.Authorization;

namespace CatalogPricing.Application.Tests.Integration;

public sealed class CatalogPricingPostgreSqlAcceptanceTests
{
    public const string ConnectionVariable = "SCRIPE_CATALOGPRICING_POSTGRESQL_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_CATALOG_TEST";

    [CatalogPricingPostgreSqlFact]
    public async Task CapturePending_persists_atomically_replays_normalized_key_conflicts_changed_intent_and_serializes_race()
    {
        var connectionString = RequireApprovedConnection();
        var seed = SyntheticGraph.Create();

        await using (var migrationContext = CreateContext(connectionString, seed.TenantId))
        {
            await migrationContext.Database.MigrateAsync();
        }

        try
        {
            await SeedGraphAsync(connectionString, seed);

            await using (var seededContext = CreateContext(connectionString, seed.TenantId))
            {
                var seededQuote = await new PriceQuoteRepository(seededContext).GetByIdAsync(seed.QuoteId);
                var seededOffering = await new OfferingRepository(seededContext).GetByIdAsync(seed.OfferingId);
                var seededRental = await new ResourceRentalOfferingRepository(seededContext).GetByOfferingIdAsync(seed.OfferingId);
                Assert.NotNull(seededQuote);
                Assert.Equal(seed.PayerPartyId, seededQuote.PartyId);
                Assert.Equal(1, seededQuote.Quantity);
                Assert.Equal(seed.StartUtc, seededQuote.RequestedStartUtc);
                Assert.Equal(seed.EndUtc, seededQuote.RequestedEndUtc);
                Assert.NotNull(seededOffering);
                Assert.Equal(OfferingStatus.Published, seededOffering.Status);
                Assert.NotNull(seededRental);
                Assert.Equal(seed.ResourceId, seededRental.ResourceId);
            }

            var paddedKey = $"  capture-{Guid.NewGuid():N}  ";
            var normalizedKey = paddedKey.Trim();
            var firstRequest = seed.Request(paddedKey);

            PriceSnapshotCaptureResult first;
            await using (var context = CreateContext(connectionString, seed.TenantId))
            {
                var result = await BuildService(context).CapturePendingAsync(firstRequest);
                Assert.True(result.IsSuccess, result.IsFailure ? $"{result.Error.Code}: {result.Error.Message}" : null);
                Assert.False(result.Value.WasIdempotentReplay);
                first = result.Value;

                var persistedSnapshot = await context.PriceSnapshots.IgnoreQueryFilters()
                    .SingleAsync(row => row.TenantId == seed.TenantId && row.Id == first.PriceSnapshotId);
                Assert.Equal(normalizedKey, persistedSnapshot.CaptureIdempotencyKey);
                var persistedLines = await context.PriceSnapshotLines.IgnoreQueryFilters()
                    .Where(row => row.TenantId == seed.TenantId && row.PriceSnapshotId == first.PriceSnapshotId)
                    .ToListAsync();
                Assert.Single(persistedLines);
                Assert.Equal("Synthetic base charge", persistedLines[0].Description);
                Assert.Equal(125m, persistedLines[0].Amount);
            }

            await using (var replayContext = CreateContext(connectionString, seed.TenantId))
            {
                var replay = await BuildService(replayContext)
                    .CapturePendingAsync(seed.Request(normalizedKey));
                Assert.True(replay.IsSuccess);
                Assert.True(replay.Value.WasIdempotentReplay);
                Assert.Equal(first.PriceSnapshotId, replay.Value.PriceSnapshotId);

                var changedIntent = seed.Request(normalizedKey) with { PayerPartyId = Guid.NewGuid() };
                var conflict = await BuildService(replayContext).CapturePendingAsync(changedIntent);
                Assert.True(conflict.IsFailure);
                Assert.Equal(ErrorCodes.OperationConflict, conflict.Error.Code);
            }

            var raceKey = $"capture-race-{Guid.NewGuid():N}";
            var race = await RaceCaptureAsync(connectionString, seed, raceKey);
            Assert.Equal(2, race.Count(result => result.IsSuccess));
            Assert.Single(race, result => result.IsSuccess && result.Value.WasIdempotentReplay);
            Assert.Single(race.Select(result => result.Value.PriceSnapshotId).Distinct());

            await using var verificationContext = CreateContext(connectionString, seed.TenantId);
            var snapshots = await verificationContext.PriceSnapshots.IgnoreQueryFilters()
                .Where(row => row.TenantId == seed.TenantId &&
                              (row.CaptureIdempotencyKey == normalizedKey || row.CaptureIdempotencyKey == raceKey))
                .ToListAsync();
            Assert.Equal(2, snapshots.Count);
            var snapshotIds = snapshots.Select(row => row.Id).ToArray();
            var lines = await verificationContext.PriceSnapshotLines.IgnoreQueryFilters()
                .Where(row => row.TenantId == seed.TenantId && snapshotIds.Contains(row.PriceSnapshotId))
                .ToListAsync();
            Assert.Equal(2, lines.Count);
        }
        finally
        {
            await RemoveSyntheticGraphAsync(connectionString, seed);
        }
    }

    private static async Task SeedGraphAsync(string connectionString, SyntheticGraph graph)
    {
        await using var context = CreateContext(connectionString, graph.TenantId);
        context.AddRange(graph.CatalogItem, graph.Offering, graph.RentalOffering, graph.Quote, graph.QuoteLine);
        await context.SaveChangesAsync();
    }

    private static async Task<IReadOnlyList<Core.Application.Common.Result<PriceSnapshotCaptureResult>>> RaceCaptureAsync(
        string connectionString,
        SyntheticGraph graph,
        string idempotencyKey)
    {
        var barrier = new BothSavesBarrier(expectedArrivals: 2);
        await using var contextA = CreateContext(connectionString, graph.TenantId, barrier);
        await using var contextB = CreateContext(connectionString, graph.TenantId, barrier);

        var request = graph.Request(idempotencyKey);
        var taskA = BuildService(contextA).CapturePendingAsync(request);
        var taskB = BuildService(contextB).CapturePendingAsync(request);
        return await Task.WhenAll(taskA, taskB);
    }

    private static PriceSnapshotCaptureService BuildService(PostgreSqlCatalogPricingDbContext context)
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
        return new PriceSnapshotCaptureService(
            new PriceQuoteRepository(context),
            new PriceQuoteLineRepository(context),
            new PriceSnapshotRepository(context),
            new PriceSnapshotLineRepository(context),
            new ResourceRentalOfferingRepository(context),
            new OfferingRepository(context),
            new CatalogPricingUnitOfWork(context),
            localizer,
            NullLogger<PriceSnapshotCaptureService>.Instance);
    }

    private static PostgreSqlCatalogPricingDbContext CreateContext(
        string connectionString,
        Guid tenantId,
        SaveChangesInterceptor? interceptor = null)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlCatalogPricingDbContext>()
            .UseNpgsql(connectionString, provider =>
                provider.MigrationsAssembly(typeof(PostgreSqlCatalogPricingDbContext).Assembly.GetName().Name));
        if (interceptor is not null)
            optionsBuilder.AddInterceptors(interceptor);

        return new PostgreSqlCatalogPricingDbContext(
            optionsBuilder.Options,
            new DatabaseOptions
            {
                Mode = "Multi",
                Provider = "PostgreSql",
                ConnectionString = connectionString,
                EnableRetryOnFailure = false,
            },
            FakeCurrentUser.Authenticated().WithUsername("catalog-pricing-postgresql-acceptance").ForTenant(tenantId));
    }

    private static async Task RemoveSyntheticGraphAsync(string connectionString, SyntheticGraph graph)
    {
        await using var context = CreateContext(connectionString, graph.TenantId);
        var snapshotIds = await context.PriceSnapshots.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId &&
                          (row.CaptureIdempotencyKey.StartsWith("capture-") ||
                           row.CaptureIdempotencyKey.StartsWith("capture-race-")))
            .Select(row => row.Id)
            .ToArrayAsync();
        await context.PriceSnapshotLines.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId && snapshotIds.Contains(row.PriceSnapshotId))
            .ExecuteDeleteAsync();
        await context.PriceSnapshots.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId &&
                          (row.CaptureIdempotencyKey.StartsWith("capture-") ||
                           row.CaptureIdempotencyKey.StartsWith("capture-race-")))
            .ExecuteDeleteAsync();
        await context.PriceQuoteLines.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId && row.PriceQuoteId == graph.QuoteId)
            .ExecuteDeleteAsync();
        await context.PriceQuotes.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId && row.Id == graph.QuoteId)
            .ExecuteDeleteAsync();
        await context.ResourceRentalOfferings.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId && row.Id == graph.RentalOfferingId)
            .ExecuteDeleteAsync();
        await context.Offerings.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId && row.Id == graph.OfferingId)
            .ExecuteDeleteAsync();
        await context.CatalogItems.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId && row.Id == graph.CatalogItemId)
            .ExecuteDeleteAsync();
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
            throw new InvalidOperationException("CatalogPricing acceptance requires the exact approved loopback scratch database.");

        return connectionString;
    }

    private sealed class BothSavesBarrier(int expectedArrivals) : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _arrivals) == expectedArrivals)
                _bothArrived.TrySetResult();
            await _bothArrived.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    private sealed class SyntheticGraph
    {
        public Guid TenantId { get; } = Guid.NewGuid();
        public Guid CatalogItemId { get; } = Guid.NewGuid();
        public Guid OfferingId { get; } = Guid.NewGuid();
        public Guid RentalOfferingId { get; } = Guid.NewGuid();
        public Guid QuoteId { get; } = Guid.NewGuid();
        public Guid QuoteLineId { get; } = Guid.NewGuid();
        public Guid ReservationId { get; } = Guid.NewGuid();
        public Guid ResourceId { get; } = Guid.NewGuid();
        public Guid PayerPartyId { get; } = Guid.NewGuid();
        public DateTime StartUtc { get; } = new(
            DateTime.UtcNow.AddDays(2).Ticks / 10 * 10,
            DateTimeKind.Utc);
        public DateTime EndUtc => StartUtc.AddHours(1);

        public CatalogItem CatalogItem { get; }
        public Offering Offering { get; }
        public ResourceRentalOffering RentalOffering { get; }
        public PriceQuote Quote { get; }
        public PriceQuoteLine QuoteLine { get; }

        private SyntheticGraph()
        {
            CatalogItem = new CatalogItem
            {
                Id = CatalogItemId,
                TenantId = TenantId,
                Name = "Synthetic acceptance catalog item",
                Code = $"TEST-{Guid.NewGuid():N}"[..25],
                Status = CatalogItemStatus.Active,
            };
            Offering = new Offering
            {
                Id = OfferingId,
                TenantId = TenantId,
                CatalogItemId = CatalogItemId,
                Name = "Synthetic acceptance offering",
                Status = OfferingStatus.Published,
                DefaultCurrencyCode = "USD",
            };
            RentalOffering = new ResourceRentalOffering
            {
                Id = RentalOfferingId,
                TenantId = TenantId,
                OfferingId = OfferingId,
                ResourceId = ResourceId,
            };
            Quote = new PriceQuote
            {
                Id = QuoteId,
                TenantId = TenantId,
                QuoteNumber = $"Q-{Guid.NewGuid():N}"[..25],
                OfferingId = OfferingId,
                SchedulableResourceId = ResourceId,
                PartyId = PayerPartyId,
                Quantity = 1,
                RequestedStartUtc = StartUtc,
                RequestedEndUtc = EndUtc,
                CurrencyCode = "USD",
                SubtotalAmount = 125m,
                GrandTotal = 125m,
                Status = PriceQuoteStatus.Active,
                ExpiresAtUtc = DateTime.UtcNow.AddHours(1),
            };
            QuoteLine = new PriceQuoteLine
            {
                Id = QuoteLineId,
                TenantId = TenantId,
                PriceQuoteId = QuoteId,
                Description = "Synthetic base charge",
                LineType = PriceQuoteLineType.BaseCharge,
                Amount = 125m,
                SortOrder = 0,
            };
        }

        public static SyntheticGraph Create() => new();

        public PriceSnapshotCaptureRequest Request(string key) => new(
            TenantId,
            QuoteId,
            ReservationId,
            ResourceId,
            PayerPartyId,
            1,
            StartUtc,
            EndUtc,
            key,
            null);
    }
}

public sealed class CatalogPricingPostgreSqlFactAttribute : FactAttribute
{
    public CatalogPricingPostgreSqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(
                CatalogPricingPostgreSqlAcceptanceTests.ConnectionVariable)))
            Skip = $"Set {CatalogPricingPostgreSqlAcceptanceTests.ConnectionVariable} to run against the approved disposable PostgreSQL database.";
    }
}
