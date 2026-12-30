using System.Net;
using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.Commands;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Application.Services;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using CatalogPricing.Infrastructure.Persistence;
using CatalogPricing.Infrastructure.Persistence.Repositories;
using Core.Application.Abstractions;
using Core.Application.Localization;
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
using TestCommon.Authorization;
using TestCommon.Persistence;

namespace CatalogPricing.Application.Tests.Integration;

public sealed class CatalogPricingPostgreSqlAcceptanceTests
{
    public const string ConnectionVariable = "SCRIPE_CATALOGPRICING_POSTGRESQL_TEST";
    public const string SqlServerConnectionVariable = "SCRIPE_CATALOGPRICING_SQLSERVER_TEST";
    private const string ApprovedDatabase = "SCRIPE_SHARED_SF_CATALOG_TEST";
    private const string ApprovedSqlServerDatabase = "SCRIPE_SHARED_SF_CATALOG_SQLSERVER_TEST";

    [CatalogPricingPostgreSqlFact]
    public async Task Failed_save_retry_coalesces_audit_snapshot_in_catalogpricing_context()
    {
        var connectionString = RequireApprovedConnection();
        var tenantId = Guid.NewGuid();
        var catalogItemId = Guid.NewGuid();
        const string failedSnapshot = "Synthetic failed CatalogPricing save";
        const string retriedSnapshot = "Synthetic retried CatalogPricing save";

        await using (var migrationContext = CreateContext(connectionString, tenantId))
            await migrationContext.Database.MigrateAsync();
        await EnsureOutboxTablesAsync(connectionString, tenantId);

        var currentUser = FakeCurrentUser
            .Authenticated()
            .WithUsername("catalog-pricing-audit-retry-acceptance")
            .ForTenant(tenantId);
        var auditServices = new ServiceCollection();
        auditServices.AddScoped<ICurrentUser>(_ => currentUser);
        using var auditProvider = auditServices.BuildServiceProvider();
        var auditInterceptor = new AuditableEntityInterceptor(
            auditProvider.GetRequiredService<IServiceScopeFactory>()
        );
        var transactionInterceptor = new AuditableEntityTransactionInterceptor(auditInterceptor);
        var failOnce = new FailOnceCatalogItemSaveInterceptor(catalogItemId);
        var auditEventId = Guid.Empty;

        try
        {
            await using (
                var context = CreateContext(
                    connectionString,
                    tenantId,
                    auditInterceptor,
                    transactionInterceptor,
                    failOnce
                )
            )
            {
                context.CatalogItems.Add(
                    new CatalogItem
                    {
                        Id = catalogItemId,
                        TenantId = tenantId,
                        Name = failedSnapshot,
                        Code = $"AUD-{Guid.NewGuid():N}",
                    }
                );

                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    context.SaveChangesAsync()
                );
                var pendingAudit = Assert.Single(context.OutboxMessages.Local, message =>
                    message.Type
                        == typeof(Core.Domain.Events.EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                    && message.Content.Contains(
                        catalogItemId.ToString("D"),
                        StringComparison.Ordinal
                    )
                );
                auditEventId = pendingAudit.Id;

                var item = Assert.Single(context.CatalogItems.Local, row =>
                    row.Id == catalogItemId
                );
                item.Name = retriedSnapshot;
                await context.SaveChangesAsync();
            }

            await using var verification = CreateContext(connectionString, tenantId);
            var persistedItem = await verification
                .CatalogItems.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(row => row.TenantId == tenantId && row.Id == catalogItemId);
            Assert.Equal(retriedSnapshot, persistedItem.Name);

            var auditMessages = await verification
                .OutboxMessages.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(message =>
                    message.Type
                        == typeof(Core.Domain.Events.EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                    && message.Content.Contains(catalogItemId.ToString("D"))
                )
                .ToListAsync();
            var committedAudit = Assert.Single(auditMessages);
            Assert.Equal(auditEventId, committedAudit.Id);
            Assert.Contains(retriedSnapshot, committedAudit.Content, StringComparison.Ordinal);
            Assert.DoesNotContain(failedSnapshot, committedAudit.Content, StringComparison.Ordinal);
        }
        finally
        {
            await using var cleanup = CreateContext(connectionString, tenantId);
            await cleanup
                .CatalogItems.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.Id == catalogItemId)
                .ExecuteDeleteAsync();

            try
            {
                await cleanup
                    .OutboxMessages.IgnoreQueryFilters()
                    .Where(message =>
                        message.Type
                            == typeof(Core.Domain.Events.EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                        && message.Content.Contains(catalogItemId.ToString("D"))
                    )
                    .ExecuteDeleteAsync();
            }
            catch (PostgresException exception)
                when (exception.SqlState == PostgresErrorCodes.UndefinedTable)
            {
                // The CatalogItem must still be removed if outbox provisioning failed.
            }
        }
    }

    [CatalogPricingSqlServerFact]
    public async Task CalculateQuote_persists_replays_and_resolves_same_and_changed_payload_races_on_localdb()
    {
        var connectionString = RequireApprovedSqlServerConnection();
        var seed = SyntheticGraph.Create();
        await using (var migrationContext = CreateSqlServerContext(connectionString, seed.TenantId))
            await migrationContext.Database.MigrateAsync();

        var normalKey = $"sf-calc-{Guid.NewGuid():N}";
        var sameRaceKey = $"sf-calc-{Guid.NewGuid():N}";
        var changedRaceKey = $"sf-calc-{Guid.NewGuid():N}";
        try
        {
            await using (var seedContext = CreateSqlServerContext(connectionString, seed.TenantId))
            {
                seedContext.AddRange(
                    seed.CatalogItem,
                    seed.Offering,
                    seed.RentalOffering,
                    seed.Quote,
                    seed.QuoteLine
                );
                await seedContext.SaveChangesAsync();
            }

            PriceQuoteResponse created;
            await using (var context = CreateSqlServerContext(connectionString, seed.TenantId))
            {
                var result = await BuildQuoteHandler(context, seed, canAccess: true)
                    .Handle(QuoteCommand(seed, normalKey), CancellationToken.None);
                Assert.True(
                    result.IsSuccess,
                    result.IsFailure ? $"{result.Error.Code}: {result.Error.Message}" : null
                );
                created = result.Value;
                Assert.False(created.WasIdempotentReplay);
                Assert.Equal(25m, created.GrandTotal);
            }

            await using (
                var replayContext = CreateSqlServerContext(connectionString, seed.TenantId)
            )
            {
                var replay = await BuildQuoteHandler(replayContext, seed, canAccess: true)
                    .Handle(QuoteCommand(seed, normalKey), CancellationToken.None);
                Assert.True(replay.IsSuccess);
                Assert.True(replay.Value.WasIdempotentReplay);
                Assert.Equal(created.QuoteNumber, replay.Value.QuoteNumber);
                Assert.Equal(created.GrandTotal, replay.Value.GrandTotal);
            }

            var samePayloadRace = await RaceSqlServerQuoteAsync(
                connectionString,
                seed,
                sameRaceKey,
                sameQuantity: true
            );
            Assert.Equal(2, samePayloadRace.Count(result => result.IsSuccess));
            Assert.Single(samePayloadRace, result =>
                result.IsSuccess && result.Value.WasIdempotentReplay
            );
            Assert.Single(samePayloadRace.Select(result => result.Value.QuoteNumber).Distinct());

            var changedPayloadRace = await RaceSqlServerQuoteAsync(
                connectionString,
                seed,
                changedRaceKey,
                sameQuantity: false
            );
            Assert.Single(changedPayloadRace, result =>
                result.IsSuccess && !result.Value.WasIdempotentReplay
            );
            Assert.Single(changedPayloadRace, result =>
                result.IsFailure && result.Error.Code == ErrorCodes.OperationConflict
            );

            await using var verificationContext = CreateSqlServerContext(
                connectionString,
                seed.TenantId
            );
            var persistedQuotes = await verificationContext
                .PriceQuotes.IgnoreQueryFilters()
                .Where(quote =>
                    quote.TenantId == seed.TenantId
                    && (
                        quote.CalculationIdempotencyKey == normalKey
                        || quote.CalculationIdempotencyKey == sameRaceKey
                        || quote.CalculationIdempotencyKey == changedRaceKey
                    )
                )
                .ToListAsync();
            Assert.Equal(3, persistedQuotes.Count);
            var persistedQuoteIds = persistedQuotes.Select(quote => quote.Id).ToArray();
            var persistedLines = await verificationContext
                .PriceQuoteLines.IgnoreQueryFilters()
                .Where(line =>
                    line.TenantId == seed.TenantId && persistedQuoteIds.Contains(line.PriceQuoteId)
                )
                .ToListAsync();
            Assert.Equal(3, persistedLines.Count);
        }
        finally
        {
            await using var cleanupContext = CreateSqlServerContext(
                connectionString,
                seed.TenantId
            );
            await RemoveCalculatedQuotesAsync(
                cleanupContext,
                seed.TenantId,
                [normalKey, sameRaceKey, changedRaceKey]
            );
            await cleanupContext
                .PriceQuoteLines.IgnoreQueryFilters()
                .Where(row => row.TenantId == seed.TenantId && row.PriceQuoteId == seed.QuoteId)
                .ExecuteDeleteAsync();
            await cleanupContext
                .PriceQuotes.IgnoreQueryFilters()
                .Where(row => row.TenantId == seed.TenantId && row.Id == seed.QuoteId)
                .ExecuteDeleteAsync();
            await cleanupContext
                .ResourceRentalOfferings.IgnoreQueryFilters()
                .Where(row => row.TenantId == seed.TenantId && row.Id == seed.RentalOfferingId)
                .ExecuteDeleteAsync();
            await cleanupContext
                .Offerings.IgnoreQueryFilters()
                .Where(row => row.TenantId == seed.TenantId && row.Id == seed.OfferingId)
                .ExecuteDeleteAsync();
            await cleanupContext
                .CatalogItems.IgnoreQueryFilters()
                .Where(row => row.TenantId == seed.TenantId && row.Id == seed.CatalogItemId)
                .ExecuteDeleteAsync();
        }
    }

    [CatalogPricingPostgreSqlFact]
    public async Task CalculateQuote_persists_replays_with_current_scope_and_recovers_same_and_changed_payload_races()
    {
        var connectionString = RequireApprovedConnection();
        var seed = SyntheticGraph.Create();
        await using (var migrationContext = CreateContext(connectionString, seed.TenantId))
            await migrationContext.Database.MigrateAsync();

        var normalKey = $"sf-calc-{Guid.NewGuid():N}";
        var sameRaceKey = $"sf-calc-{Guid.NewGuid():N}";
        var changedRaceKey = $"sf-calc-{Guid.NewGuid():N}";
        try
        {
            await SeedGraphAsync(connectionString, seed);
            PriceQuoteResponse created;
            await using (var context = CreateContext(connectionString, seed.TenantId))
            {
                var result = await BuildQuoteHandler(context, seed, canAccess: true)
                    .Handle(QuoteCommand(seed, normalKey), CancellationToken.None);
                Assert.True(
                    result.IsSuccess,
                    result.IsFailure ? $"{result.Error.Code}: {result.Error.Message}" : null
                );
                created = result.Value;
                Assert.False(created.WasIdempotentReplay);
                Assert.Equal(25m, created.GrandTotal);
            }

            await using (var replayContext = CreateContext(connectionString, seed.TenantId))
            {
                var replay = await BuildQuoteHandler(replayContext, seed, canAccess: true)
                    .Handle(QuoteCommand(seed, normalKey), CancellationToken.None);
                Assert.True(replay.IsSuccess);
                Assert.True(replay.Value.WasIdempotentReplay);
                Assert.Equal(created.QuoteNumber, replay.Value.QuoteNumber);
                Assert.Equal(created.GrandTotal, replay.Value.GrandTotal);
            }

            await using (var revokedContext = CreateContext(connectionString, seed.TenantId))
            {
                var revoked = await BuildQuoteHandler(revokedContext, seed, canAccess: false)
                    .Handle(QuoteCommand(seed, normalKey), CancellationToken.None);
                Assert.True(revoked.IsFailure);
                Assert.Equal(ErrorCodes.NotFound, revoked.Error.Code);
            }

            var samePayloadRace = await RaceQuoteAsync(
                connectionString,
                seed,
                sameRaceKey,
                sameQuantity: true
            );
            Assert.Equal(2, samePayloadRace.Count(result => result.IsSuccess));
            Assert.Single(samePayloadRace, result =>
                result.IsSuccess && result.Value.WasIdempotentReplay
            );
            Assert.Single(samePayloadRace.Select(result => result.Value.QuoteNumber).Distinct());

            var changedPayloadRace = await RaceQuoteAsync(
                connectionString,
                seed,
                changedRaceKey,
                sameQuantity: false
            );
            Assert.Single(changedPayloadRace, result =>
                result.IsSuccess && !result.Value.WasIdempotentReplay
            );
            Assert.Single(changedPayloadRace, result =>
                result.IsFailure && result.Error.Code == ErrorCodes.OperationConflict
            );

            await using var verificationContext = CreateContext(connectionString, seed.TenantId);
            var persistedQuotes = await verificationContext
                .PriceQuotes.IgnoreQueryFilters()
                .Where(quote =>
                    quote.TenantId == seed.TenantId
                    && (
                        quote.CalculationIdempotencyKey == normalKey
                        || quote.CalculationIdempotencyKey == sameRaceKey
                        || quote.CalculationIdempotencyKey == changedRaceKey
                    )
                )
                .ToListAsync();
            Assert.Equal(3, persistedQuotes.Count);
            var persistedQuoteIds = persistedQuotes.Select(quote => quote.Id).ToArray();
            var persistedLines = await verificationContext
                .PriceQuoteLines.IgnoreQueryFilters()
                .Where(line =>
                    line.TenantId == seed.TenantId && persistedQuoteIds.Contains(line.PriceQuoteId)
                )
                .ToListAsync();
            Assert.Equal(3, persistedLines.Count);
        }
        finally
        {
            await RemoveCalculatedQuotesAsync(
                connectionString,
                seed.TenantId,
                [normalKey, sameRaceKey, changedRaceKey]
            );
            await RemoveSyntheticGraphAsync(connectionString, seed);
        }
    }

    [CatalogPricingPostgreSqlFact]
    public async Task CalculateQuote_scopes_same_idempotency_key_to_each_tenant()
    {
        var connectionString = RequireApprovedConnection();
        var tenantA = SyntheticGraph.Create();
        var tenantB = SyntheticGraph.Create();
        var sharedKey = $"sf-tenant-key-{Guid.NewGuid():N}";
        await using (var migrationContext = CreateContext(connectionString, tenantA.TenantId))
            await migrationContext.Database.MigrateAsync();

        try
        {
            await SeedGraphAsync(connectionString, tenantA);
            await SeedGraphAsync(connectionString, tenantB);

            PriceQuoteResponse quoteA;
            await using (var contextA = CreateContext(connectionString, tenantA.TenantId))
            {
                var result = await BuildQuoteHandler(contextA, tenantA, canAccess: true)
                    .Handle(QuoteCommand(tenantA, sharedKey), CancellationToken.None);
                Assert.True(
                    result.IsSuccess,
                    result.IsFailure ? $"{result.Error.Code}: {result.Error.Message}" : null
                );
                quoteA = result.Value;
            }

            PriceQuoteResponse quoteB;
            await using (var contextB = CreateContext(connectionString, tenantB.TenantId))
            {
                var result = await BuildQuoteHandler(contextB, tenantB, canAccess: true)
                    .Handle(QuoteCommand(tenantB, sharedKey), CancellationToken.None);
                Assert.True(
                    result.IsSuccess,
                    result.IsFailure ? $"{result.Error.Code}: {result.Error.Message}" : null
                );
                quoteB = result.Value;
            }

            Assert.NotEqual(quoteA.QuoteNumber, quoteB.QuoteNumber);

            await using (var replayContextA = CreateContext(connectionString, tenantA.TenantId))
            {
                var replay = await BuildQuoteHandler(replayContextA, tenantA, canAccess: true)
                    .Handle(QuoteCommand(tenantA, sharedKey), CancellationToken.None);
                Assert.True(replay.IsSuccess);
                Assert.True(replay.Value.WasIdempotentReplay);
                Assert.Equal(quoteA.QuoteNumber, replay.Value.QuoteNumber);
            }

            await using (var replayContextB = CreateContext(connectionString, tenantB.TenantId))
            {
                var replay = await BuildQuoteHandler(replayContextB, tenantB, canAccess: true)
                    .Handle(QuoteCommand(tenantB, sharedKey), CancellationToken.None);
                Assert.True(replay.IsSuccess);
                Assert.True(replay.Value.WasIdempotentReplay);
                Assert.Equal(quoteB.QuoteNumber, replay.Value.QuoteNumber);
            }

            await using var verificationContext = CreateContext(connectionString, Guid.NewGuid());
            var persistedQuotes = await verificationContext
                .PriceQuotes.IgnoreQueryFilters()
                .Where(quote =>
                    quote.CalculationIdempotencyKey == sharedKey
                    && (quote.TenantId == tenantA.TenantId || quote.TenantId == tenantB.TenantId)
                )
                .ToListAsync();
            Assert.Equal(2, persistedQuotes.Count);
            Assert.Contains(persistedQuotes, quote =>
                quote.TenantId == tenantA.TenantId && quote.QuoteNumber == quoteA.QuoteNumber
            );
            Assert.Contains(persistedQuotes, quote =>
                quote.TenantId == tenantB.TenantId && quote.QuoteNumber == quoteB.QuoteNumber
            );
        }
        finally
        {
            await RemoveCalculatedQuotesAsync(connectionString, tenantA.TenantId, [sharedKey]);
            await RemoveCalculatedQuotesAsync(connectionString, tenantB.TenantId, [sharedKey]);
            await RemoveSyntheticGraphAsync(connectionString, tenantA);
            await RemoveSyntheticGraphAsync(connectionString, tenantB);
        }
    }

    [CatalogPricingSqlServerFact]
    public async Task CalculateQuote_scopes_same_idempotency_key_to_each_tenant_on_sql_server()
    {
        var connectionString = RequireApprovedSqlServerConnection();
        var tenantA = SyntheticGraph.Create();
        var tenantB = SyntheticGraph.Create();
        var sharedKey = $"sf-tenant-key-{Guid.NewGuid():N}";
        await using (
            var migrationContext = CreateSqlServerContext(connectionString, tenantA.TenantId)
        )
            await migrationContext.Database.MigrateAsync();

        try
        {
            await using (
                var seedContextA = CreateSqlServerContext(connectionString, tenantA.TenantId)
            )
                await SeedGraphAsync(seedContextA, tenantA);
            await using (
                var seedContextB = CreateSqlServerContext(connectionString, tenantB.TenantId)
            )
                await SeedGraphAsync(seedContextB, tenantB);

            PriceQuoteResponse quoteA;
            await using (var contextA = CreateSqlServerContext(connectionString, tenantA.TenantId))
            {
                var result = await BuildQuoteHandler(contextA, tenantA, canAccess: true)
                    .Handle(QuoteCommand(tenantA, sharedKey), CancellationToken.None);
                Assert.True(
                    result.IsSuccess,
                    result.IsFailure ? $"{result.Error.Code}: {result.Error.Message}" : null
                );
                quoteA = result.Value;
            }

            PriceQuoteResponse quoteB;
            await using (var contextB = CreateSqlServerContext(connectionString, tenantB.TenantId))
            {
                var result = await BuildQuoteHandler(contextB, tenantB, canAccess: true)
                    .Handle(QuoteCommand(tenantB, sharedKey), CancellationToken.None);
                Assert.True(
                    result.IsSuccess,
                    result.IsFailure ? $"{result.Error.Code}: {result.Error.Message}" : null
                );
                quoteB = result.Value;
            }

            Assert.NotEqual(quoteA.QuoteNumber, quoteB.QuoteNumber);

            await using (
                var replayContextA = CreateSqlServerContext(connectionString, tenantA.TenantId)
            )
            {
                var replay = await BuildQuoteHandler(replayContextA, tenantA, canAccess: true)
                    .Handle(QuoteCommand(tenantA, sharedKey), CancellationToken.None);
                Assert.True(replay.IsSuccess);
                Assert.True(replay.Value.WasIdempotentReplay);
                Assert.Equal(quoteA.QuoteNumber, replay.Value.QuoteNumber);
            }

            await using (
                var replayContextB = CreateSqlServerContext(connectionString, tenantB.TenantId)
            )
            {
                var replay = await BuildQuoteHandler(replayContextB, tenantB, canAccess: true)
                    .Handle(QuoteCommand(tenantB, sharedKey), CancellationToken.None);
                Assert.True(replay.IsSuccess);
                Assert.True(replay.Value.WasIdempotentReplay);
                Assert.Equal(quoteB.QuoteNumber, replay.Value.QuoteNumber);
            }

            await using var verificationContext = CreateSqlServerContext(
                connectionString,
                Guid.NewGuid()
            );
            var persistedQuotes = await verificationContext
                .PriceQuotes.IgnoreQueryFilters()
                .Where(quote =>
                    quote.CalculationIdempotencyKey == sharedKey
                    && (quote.TenantId == tenantA.TenantId || quote.TenantId == tenantB.TenantId)
                )
                .ToListAsync();
            Assert.Equal(2, persistedQuotes.Count);
            Assert.Contains(persistedQuotes, quote =>
                quote.TenantId == tenantA.TenantId && quote.QuoteNumber == quoteA.QuoteNumber
            );
            Assert.Contains(persistedQuotes, quote =>
                quote.TenantId == tenantB.TenantId && quote.QuoteNumber == quoteB.QuoteNumber
            );
        }
        finally
        {
            foreach (var graph in new[] { tenantA, tenantB })
            {
                await using var cleanupContext = CreateSqlServerContext(
                    connectionString,
                    graph.TenantId
                );
                await RemoveCalculatedQuotesAsync(cleanupContext, graph.TenantId, [sharedKey]);
                await RemoveSyntheticGraphAsync(cleanupContext, graph);
            }
        }
    }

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
                var seededQuote = await new PriceQuoteRepository(seededContext).GetByIdAsync(
                    seed.QuoteId
                );
                var seededOffering = await new OfferingRepository(seededContext).GetByIdAsync(
                    seed.OfferingId
                );
                var seededRental = await new ResourceRentalOfferingRepository(
                    seededContext
                ).GetByOfferingIdAsync(seed.OfferingId);
                Assert.NotNull(seededQuote);
                Assert.Equal(seed.PayerContactId, seededQuote.ContactId);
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
                Assert.True(
                    result.IsSuccess,
                    result.IsFailure ? $"{result.Error.Code}: {result.Error.Message}" : null
                );
                Assert.False(result.Value.WasIdempotentReplay);
                first = result.Value;

                var persistedSnapshot = await context
                    .PriceSnapshots.IgnoreQueryFilters()
                    .SingleAsync(row =>
                        row.TenantId == seed.TenantId && row.Id == first.PriceSnapshotId
                    );
                Assert.Equal(normalizedKey, persistedSnapshot.CaptureIdempotencyKey);
                var persistedLines = await context
                    .PriceSnapshotLines.IgnoreQueryFilters()
                    .Where(row =>
                        row.TenantId == seed.TenantId
                        && row.PriceSnapshotId == first.PriceSnapshotId
                    )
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

                var changedIntent = seed.Request(normalizedKey) with
                {
                    PayerContactId = Guid.NewGuid(),
                };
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
            var snapshots = await verificationContext
                .PriceSnapshots.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == seed.TenantId
                    && (
                        row.CaptureIdempotencyKey == normalizedKey
                        || row.CaptureIdempotencyKey == raceKey
                    )
                )
                .ToListAsync();
            Assert.Equal(2, snapshots.Count);
            var snapshotIds = snapshots.Select(row => row.Id).ToArray();
            var lines = await verificationContext
                .PriceSnapshotLines.IgnoreQueryFilters()
                .Where(row =>
                    row.TenantId == seed.TenantId && snapshotIds.Contains(row.PriceSnapshotId)
                )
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
        await SeedGraphAsync(context, graph);
    }

    private static async Task SeedGraphAsync(CatalogPricingDbContext context, SyntheticGraph graph)
    {
        context.AddRange(
            graph.CatalogItem,
            graph.Offering,
            graph.RentalOffering,
            graph.Quote,
            graph.QuoteLine
        );
        await context.SaveChangesAsync();
    }

    private static async Task<
        IReadOnlyList<Core.Application.Common.Result<PriceSnapshotCaptureResult>>
    > RaceCaptureAsync(string connectionString, SyntheticGraph graph, string idempotencyKey)
    {
        var barrier = new BothSavesBarrier(expectedArrivals: 2);
        await using var contextA = CreateContext(connectionString, graph.TenantId, barrier);
        await using var contextB = CreateContext(connectionString, graph.TenantId, barrier);

        var request = graph.Request(idempotencyKey);
        var taskA = BuildService(contextA).CapturePendingAsync(request);
        var taskB = BuildService(contextB).CapturePendingAsync(request);
        return await Task.WhenAll(taskA, taskB);
    }

    private static async Task<
        IReadOnlyList<Core.Application.Common.Result<PriceQuoteResponse>>
    > RaceQuoteAsync(
        string connectionString,
        SyntheticGraph graph,
        string idempotencyKey,
        bool sameQuantity
    )
    {
        var barrier = new BothSavesBarrier(expectedArrivals: 2);
        await using var contextA = CreateContext(connectionString, graph.TenantId, barrier);
        await using var contextB = CreateContext(connectionString, graph.TenantId, barrier);
        var commandA = QuoteCommand(graph, idempotencyKey, quantity: 2);
        var commandB = QuoteCommand(graph, idempotencyKey, quantity: sameQuantity ? 2 : 3);
        var taskA = BuildQuoteHandler(contextA, graph, canAccess: true)
            .Handle(commandA, CancellationToken.None);
        var taskB = BuildQuoteHandler(contextB, graph, canAccess: true)
            .Handle(commandB, CancellationToken.None);
        return await Task.WhenAll(taskA, taskB);
    }

    private static async Task<
        IReadOnlyList<Core.Application.Common.Result<PriceQuoteResponse>>
    > RaceSqlServerQuoteAsync(
        string connectionString,
        SyntheticGraph graph,
        string idempotencyKey,
        bool sameQuantity
    )
    {
        var barrier = new BothSavesBarrier(expectedArrivals: 2);
        await using var contextA = CreateSqlServerContext(
            connectionString,
            graph.TenantId,
            barrier
        );
        await using var contextB = CreateSqlServerContext(
            connectionString,
            graph.TenantId,
            barrier
        );
        var commandA = QuoteCommand(graph, idempotencyKey, quantity: 2);
        var commandB = QuoteCommand(graph, idempotencyKey, quantity: sameQuantity ? 2 : 3);
        var taskA = BuildQuoteHandler(contextA, graph, canAccess: true)
            .Handle(commandA, CancellationToken.None);
        var taskB = BuildQuoteHandler(contextB, graph, canAccess: true)
            .Handle(commandB, CancellationToken.None);
        return await Task.WhenAll(taskA, taskB);
    }

    private static CalculatePriceQuoteCommandHandler BuildQuoteHandler(
        CatalogPricingDbContext context,
        SyntheticGraph graph,
        bool canAccess
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(graph.TenantId);
        currentUser.HasPermission("catalog-pricing.calculate-quote.view").Returns(true);
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt("offering").Returns(graph.OfferingId);
        ids.TryDecrypt("resource").Returns(graph.ResourceId);
        ids.TryDecrypt("contact").Returns(graph.PayerContactId);
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("N"));
        var contacts = Substitute.For<IContactReader>();
        contacts
            .GetByIdAsync(graph.TenantId, graph.PayerContactId, Arg.Any<CancellationToken>())
            .Returns(new ContactSummary(graph.PayerContactId, graph.TenantId, "Synthetic customer"));
        var resources = Substitute.For<ISchedulableResourceReader>();
        resources
            .GetByIdAsync(graph.TenantId, graph.ResourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResourceSummary(
                    graph.ResourceId,
                    graph.TenantId,
                    graph.ProfileId,
                    true
                )
            );
        var profiles = Substitute.For<IFacilityResourceProfileReader>();
        profiles
            .GetByIdAsync(graph.TenantId, graph.ProfileId, Arg.Any<CancellationToken>())
            .Returns(
                new FacilityResourceProfileSummary(
                    graph.ProfileId,
                    graph.TenantId,
                    "Synthetic profile",
                    true,
                    true,
                    1,
                    graph.FacilityId,
                    graph.SiteId
                )
            );
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .CanAccessAsync(
                graph.TenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(canAccess);
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(graph.StartUtc.AddHours(-1));
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(call => call.Arg<string>());
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

        return new CalculatePriceQuoteCommandHandler(
            new OfferingRepository(context),
            new ResourceRentalOfferingRepository(context),
            Substitute.For<ICustomerAgreementRateRepository>(),
            EmptyPricingRuleRepository(),
            EmptyDiscountRuleRepository(),
            EffectivePriceEntryRepository(graph),
            Substitute.For<ITaxCategoryRepository>(),
            new PriceQuoteRepository(context),
            new PriceQuoteLineRepository(context),
            new CatalogPricingUnitOfWork(context),
            currentUser,
            ids,
            contacts,
            resources,
            new CatalogPricingOperationalScopeGuard(currentUser, profiles, scopeResolver),
            clock,
            localizer,
            NullLogger<CalculatePriceQuoteCommandHandler>.Instance
        );
    }

    private static IPriceEntryRepository EffectivePriceEntryRepository(SyntheticGraph graph)
    {
        var repository = Substitute.For<IPriceEntryRepository>();
        repository
            .GetEffectiveByOfferingAsync(
                graph.OfferingId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new EffectivePriceBookEntry(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    graph.OfferingId,
                    10,
                    25m,
                    "USD",
                    graph.StartUtc.AddDays(-1),
                    null
                ),
            ]);
        return repository;
    }

    private static IPricingRuleRepository EmptyPricingRuleRepository()
    {
        var repository = Substitute.For<IPricingRuleRepository>();
        repository.GetByOfferingIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        return repository;
    }

    private static IDiscountRuleRepository EmptyDiscountRuleRepository()
    {
        var repository = Substitute.For<IDiscountRuleRepository>();
        repository.GetByOfferingIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        return repository;
    }

    private static CalculatePriceQuoteCommand QuoteCommand(
        SyntheticGraph graph,
        string key,
        int quantity = 1
    ) =>
        new(
            "offering",
            "resource",
            "contact",
            quantity,
            graph.StartUtc,
            graph.EndUtc,
            "USD",
            graph.StartUtc.AddMinutes(30),
            key
        );

    private static async Task RemoveCalculatedQuotesAsync(
        string connectionString,
        Guid tenantId,
        IReadOnlyCollection<string> keys
    )
    {
        await using var context = CreateContext(connectionString, tenantId);
        await RemoveCalculatedQuotesAsync(context, tenantId, keys);
    }

    private static async Task RemoveCalculatedQuotesAsync(
        CatalogPricingDbContext context,
        Guid tenantId,
        IReadOnlyCollection<string> keys
    )
    {
        var quoteIds = await context
            .PriceQuotes.IgnoreQueryFilters()
            .Where(quote =>
                quote.TenantId == tenantId && keys.Contains(quote.CalculationIdempotencyKey!)
            )
            .Select(quote => quote.Id)
            .ToArrayAsync();
        await context
            .PriceQuoteLines.IgnoreQueryFilters()
            .Where(line => line.TenantId == tenantId && quoteIds.Contains(line.PriceQuoteId))
            .ExecuteDeleteAsync();
        await context
            .PriceQuotes.IgnoreQueryFilters()
            .Where(quote =>
                quote.TenantId == tenantId && keys.Contains(quote.CalculationIdempotencyKey!)
            )
            .ExecuteDeleteAsync();
    }

    private static SqlServerCatalogPricingDbContext CreateSqlServerContext(
        string connectionString,
        Guid tenantId,
        SaveChangesInterceptor? interceptor = null
    )
    {
        var optionsBuilder =
            new DbContextOptionsBuilder<SqlServerCatalogPricingDbContext>().UseSqlServer(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(SqlServerCatalogPricingDbContext).Assembly.GetName().Name
                    )
            );
        if (interceptor is not null)
            optionsBuilder.AddInterceptors(interceptor);

        return new SqlServerCatalogPricingDbContext(
            optionsBuilder.Options,
            new DatabaseOptions
            {
                Mode = "Multi",
                Provider = "SqlServer",
                ConnectionString = connectionString,
                EnableRetryOnFailure = false,
            },
            FakeCurrentUser
                .Authenticated()
                .WithUsername("catalog-pricing-sqlserver-acceptance")
                .ForTenant(tenantId)
        );
    }

    private static PriceSnapshotCaptureService BuildService(
        PostgreSqlCatalogPricingDbContext context
    )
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
            NullLogger<PriceSnapshotCaptureService>.Instance
        );
    }

    private static PostgreSqlCatalogPricingDbContext CreateContext(
        string connectionString,
        Guid tenantId,
        params IInterceptor[] interceptors
    )
    {
        var optionsBuilder =
            new DbContextOptionsBuilder<PostgreSqlCatalogPricingDbContext>().UseNpgsql(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(PostgreSqlCatalogPricingDbContext).Assembly.GetName().Name
                    )
            );
        if (interceptors.Length > 0)
            optionsBuilder.AddInterceptors(interceptors);

        return new PostgreSqlCatalogPricingDbContext(
            optionsBuilder.Options,
            new DatabaseOptions
            {
                Mode = "Multi",
                Provider = "PostgreSql",
                ConnectionString = connectionString,
                EnableRetryOnFailure = false,
            },
            FakeCurrentUser
                .Authenticated()
                .WithUsername("catalog-pricing-postgresql-acceptance")
                .ForTenant(tenantId)
        );
    }

    private static async Task EnsureOutboxTablesAsync(string connectionString, Guid tenantId)
    {
        var services = new ServiceCollection();
        services.AddScoped<PostgreSqlCatalogPricingDbContext>(_ =>
            CreateContext(connectionString, tenantId)
        );
        await using var provider = services.BuildServiceProvider();
        var initializer = new OutboxTableInitializer(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new OutboxContextRegistry([
                new OutboxContextRegistration(typeof(PostgreSqlCatalogPricingDbContext)),
            ]),
            NullLogger<OutboxTableInitializer>.Instance
        );

        await initializer.EnsureAllTablesAsync();
    }

    private static async Task RemoveSyntheticGraphAsync(
        string connectionString,
        SyntheticGraph graph
    )
    {
        await using var context = CreateContext(connectionString, graph.TenantId);
        await RemoveSyntheticGraphAsync(context, graph);
    }

    private static async Task RemoveSyntheticGraphAsync(
        CatalogPricingDbContext context,
        SyntheticGraph graph
    )
    {
        var snapshotIds = await context
            .PriceSnapshots.IgnoreQueryFilters()
            .Where(row =>
                row.TenantId == graph.TenantId
                && (
                    row.CaptureIdempotencyKey.StartsWith("capture-")
                    || row.CaptureIdempotencyKey.StartsWith("capture-race-")
                )
            )
            .Select(row => row.Id)
            .ToArrayAsync();
        await context
            .PriceSnapshotLines.IgnoreQueryFilters()
            .Where(row =>
                row.TenantId == graph.TenantId && snapshotIds.Contains(row.PriceSnapshotId)
            )
            .ExecuteDeleteAsync();
        await context
            .PriceSnapshots.IgnoreQueryFilters()
            .Where(row =>
                row.TenantId == graph.TenantId
                && (
                    row.CaptureIdempotencyKey.StartsWith("capture-")
                    || row.CaptureIdempotencyKey.StartsWith("capture-race-")
                )
            )
            .ExecuteDeleteAsync();
        await context
            .PriceQuoteLines.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId && row.PriceQuoteId == graph.QuoteId)
            .ExecuteDeleteAsync();
        await context
            .PriceQuotes.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId && row.Id == graph.QuoteId)
            .ExecuteDeleteAsync();
        await context
            .ResourceRentalOfferings.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId && row.Id == graph.RentalOfferingId)
            .ExecuteDeleteAsync();
        await context
            .Offerings.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId && row.Id == graph.OfferingId)
            .ExecuteDeleteAsync();
        await context
            .CatalogItems.IgnoreQueryFilters()
            .Where(row => row.TenantId == graph.TenantId && row.Id == graph.CatalogItemId)
            .ExecuteDeleteAsync();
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
        if (
            !isLoopback
            || !string.Equals(builder.Database, ApprovedDatabase, StringComparison.Ordinal)
        )
            throw new InvalidOperationException(
                "CatalogPricing acceptance requires the exact approved loopback scratch database."
            );

        return connectionString;
    }

    private static string RequireApprovedSqlServerConnection() =>
        RequireSqlServerTarget(Environment.GetEnvironmentVariable(SqlServerConnectionVariable));

    private static string RequireSqlServerTarget(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"Set {SqlServerConnectionVariable} to the approved disposable SQL Server LocalDB database."
            );

        var builder = new SqlConnectionStringBuilder(connectionString);
        var approvedDefault =
            builder.DataSource.Equals(@"(localdb)\MSSQLLocalDB", StringComparison.OrdinalIgnoreCase)
            && builder.InitialCatalog == ApprovedSqlServerDatabase
            && IsolatedLocalDb.UsesLocalAuthentication(builder);
        if (!approvedDefault && !IsolatedLocalDb.IsMatch(builder, "Catalog"))
            throw new InvalidOperationException(
                "CatalogPricing acceptance requires the exact approved LocalDB scratch database with integrated security."
            );

        return builder.ConnectionString;
    }

    [Fact]
    public void ScratchCatalogMustMatchTheDedicatedInstance()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var target = new SqlConnectionStringBuilder
        {
            DataSource = $@"(localdb)\ScripeCatalog_{suffix}",
            InitialCatalog = $"{ApprovedSqlServerDatabase}_{suffix}",
            IntegratedSecurity = true,
        };
        Assert.Equal(target.ConnectionString, RequireSqlServerTarget(target.ConnectionString));
        Assert.False(IsolatedLocalDb.IsMatch(target, "Academy"));

        void Reject(Action<SqlConnectionStringBuilder> edit)
        {
            var altered = new SqlConnectionStringBuilder(target.ConnectionString);
            edit(altered);
            Assert.Throws<InvalidOperationException>(() =>
                RequireSqlServerTarget(altered.ConnectionString)
            );
        }

        Reject(c => c.DataSource = @"remote\(localdb)\MSSQLLocalDB");
        Reject(c => c.DataSource = @"(localdb)\MSSQLLocalDB");
        Reject(c => c.InitialCatalog = ApprovedSqlServerDatabase);
        Reject(c => c.InitialCatalog = $"{ApprovedSqlServerDatabase}_{Guid.NewGuid():N}");
        Reject(c => c.AttachDBFilename = "other.mdf");
        Reject(c => c.FailoverPartner = "other");
        Reject(c => c.IntegratedSecurity = false);
        Reject(c => c.UserID = "other");
        target.DataSource = @"(localdb)\MSSQLLocalDB";
        target.InitialCatalog = ApprovedSqlServerDatabase;
        Assert.Equal(target.ConnectionString, RequireSqlServerTarget(target.ConnectionString));
        Reject(c => c.DataSource += "other");
    }

    private sealed class FailOnceCatalogItemSaveInterceptor(Guid catalogItemId)
        : SaveChangesInterceptor
    {
        private int _hasFailed;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var isTargetItemAdded =
                eventData
                    .Context?.ChangeTracker.Entries<CatalogItem>()
                    .Any(entry =>
                        entry.State == EntityState.Added && entry.Entity.Id == catalogItemId
                    ) == true;

            if (isTargetItemAdded && Interlocked.Exchange(ref _hasFailed, 1) == 0)
                throw new InvalidOperationException(
                    "Synthetic failed CatalogPricing save before database commit."
                );

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class BothSavesBarrier(int expectedArrivals) : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothArrived = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _arrivals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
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
        public Guid ProfileId { get; } = Guid.NewGuid();
        public Guid FacilityId { get; } = Guid.NewGuid();
        public Guid SiteId { get; } = Guid.NewGuid();
        public Guid PayerContactId { get; } = Guid.NewGuid();
        public DateTime StartUtc { get; } =
            new(DateTime.UtcNow.AddDays(2).Ticks / 10 * 10, DateTimeKind.Utc);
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
                ContactId = PayerContactId,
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

        public PriceSnapshotCaptureRequest Request(string key) =>
            new(
                TenantId,
                QuoteId,
                ReservationId,
                ResourceId,
                PayerContactId,
                1,
                StartUtc,
                EndUtc,
                key,
                null
            );
    }
}

public sealed class CatalogPricingPostgreSqlFactAttribute : FactAttribute
{
    public CatalogPricingPostgreSqlFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    CatalogPricingPostgreSqlAcceptanceTests.ConnectionVariable
                )
            )
        )
            Skip =
                $"Set {CatalogPricingPostgreSqlAcceptanceTests.ConnectionVariable} to run against the approved disposable PostgreSQL database.";
    }
}

public sealed class CatalogPricingSqlServerFactAttribute : FactAttribute
{
    public CatalogPricingSqlServerFactAttribute()
    {
        if (
            string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    CatalogPricingPostgreSqlAcceptanceTests.SqlServerConnectionVariable
                )
            )
        )
            Skip =
                $"Set {CatalogPricingPostgreSqlAcceptanceTests.SqlServerConnectionVariable} to run against the approved disposable SQL Server LocalDB database.";
    }
}
