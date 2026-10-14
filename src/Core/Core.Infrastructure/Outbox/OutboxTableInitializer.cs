using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Outbox;

/// <summary>
/// Startup hosted service that ensures OutboxMessages and InboxMessages tables exist
/// in every registered module database. This is critical for Multi-mode deployments
/// where non-Identity modules have their own databases and don't run Identity's migrations.
/// <para>
/// In Single-mode, Identity's migrations create the tables. This initializer is a no-op
/// because the tables already exist. In Multi-mode, this creates the tables in each
/// module's database using provider-aware, idempotent SQL.
/// </para>
/// </summary>
public class OutboxTableInitializer : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OutboxContextRegistry _registry;
    private readonly ILogger<OutboxTableInitializer> _logger;

    public OutboxTableInitializer(
        IServiceScopeFactory scopeFactory,
        OutboxContextRegistry registry,
        ILogger<OutboxTableInitializer> logger)
    {
        _scopeFactory = scopeFactory;
        _registry = registry;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var contextType in _registry.ContextTypes)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var dbContext = (BaseDbContext)scope.ServiceProvider.GetRequiredService(contextType);

                // In Single mode, Identity's EF migrations own these shared tables. In Multi
                // mode, the owning Identity context still creates them through migrations;
                // this initializer only provisions the non-owning module databases.
                if (dbContext.UsesSingleDatabaseMode || dbContext.OwnsOutboxMigrations)
                {
                    _logger.LogDebug(
                        "Skipping outbox table initialization for {ContextType}; schema is migration-owned.",
                        contextType.Name);
                    continue;
                }

                await EnsureTablesAsync(dbContext, contextType.Name, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Could not ensure outbox tables for {ContextType}. " +
                    "Tables will be created by Identity migrations or on next startup.",
                    contextType.Name);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task EnsureTablesAsync(
        BaseDbContext dbContext,
        string contextName,
        CancellationToken ct)
    {
        var providerName = dbContext.Database.ProviderName ?? string.Empty;

        if (providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            await EnsureSqlServerTablesAsync(dbContext, contextName, ct);
        }
        else if (providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
                 || providerName.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            await EnsurePostgreSqlTablesAsync(dbContext, contextName, ct);
        }
        else if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
        {
            await EnsureOracleTablesAsync(dbContext, contextName, ct);
        }
        else
        {
            _logger.LogWarning(
                "Unknown database provider '{Provider}' for {Context}. Skipping outbox table initialization.",
                providerName, contextName);
        }
    }

    private async Task EnsureSqlServerTablesAsync(BaseDbContext db, string ctx, CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("""
            IF OBJECT_ID('OutboxMessages', 'U') IS NULL
            BEGIN
                CREATE TABLE [OutboxMessages] (
                    [Id]          UNIQUEIDENTIFIER NOT NULL,
                    [Type]        NVARCHAR(500)    NOT NULL,
                    [Content]     NVARCHAR(MAX)    NOT NULL,
                    [OccurredOn]  DATETIME2        NOT NULL,
                    [ProcessedOn] DATETIME2        NULL,
                    [RetryCount]  INT              NOT NULL DEFAULT 0,
                    [Error]       NVARCHAR(MAX)    NULL,
                    CONSTRAINT [PK_OutboxMessages] PRIMARY KEY ([Id])
                );
                CREATE INDEX [IX_OutboxMessages_ProcessedOn] ON [OutboxMessages] ([ProcessedOn]);
            END
            """, ct);

        await db.Database.ExecuteSqlRawAsync("""
            IF OBJECT_ID('InboxMessages', 'U') IS NULL
            BEGIN
                CREATE TABLE [InboxMessages] (
                    [EventId]     UNIQUEIDENTIFIER NOT NULL,
                    [HandlerName] NVARCHAR(500)    NOT NULL,
                    [ProcessedOn] DATETIME2        NOT NULL,
                    CONSTRAINT [PK_InboxMessages] PRIMARY KEY ([EventId], [HandlerName])
                );
                CREATE INDEX [IX_InboxMessages_ProcessedOn] ON [InboxMessages] ([ProcessedOn]);
            END
            """, ct);

        _logger.LogDebug("Outbox tables ensured for {Context} (SqlServer)", ctx);
    }

    private async Task EnsurePostgreSqlTablesAsync(BaseDbContext db, string ctx, CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "OutboxMessages" (
                "Id"          UUID            NOT NULL,
                "Type"        VARCHAR(500)    NOT NULL,
                "Content"     TEXT            NOT NULL,
                "OccurredOn"  TIMESTAMP       NOT NULL,
                "ProcessedOn" TIMESTAMP       NULL,
                "RetryCount"  INTEGER         NOT NULL DEFAULT 0,
                "Error"       TEXT            NULL,
                CONSTRAINT "PK_OutboxMessages" PRIMARY KEY ("Id")
            );
            CREATE INDEX IF NOT EXISTS "IX_OutboxMessages_ProcessedOn" ON "OutboxMessages" ("ProcessedOn");
            """, ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "InboxMessages" (
                "EventId"     UUID            NOT NULL,
                "HandlerName" VARCHAR(500)    NOT NULL,
                "ProcessedOn" TIMESTAMP       NOT NULL,
                CONSTRAINT "PK_InboxMessages" PRIMARY KEY ("EventId", "HandlerName")
            );
            CREATE INDEX IF NOT EXISTS "IX_InboxMessages_ProcessedOn" ON "InboxMessages" ("ProcessedOn");
            """, ct);

        _logger.LogDebug("Outbox tables ensured for {Context} (PostgreSql)", ctx);
    }

    private async Task EnsureOracleTablesAsync(BaseDbContext db, string ctx, CancellationToken ct)
    {
        // Oracle: use EXECUTE IMMEDIATE with exception handling for IF NOT EXISTS
        await db.Database.ExecuteSqlRawAsync("""
            BEGIN
                EXECUTE IMMEDIATE '
                    CREATE TABLE "OUTBOXMESSAGES" (
                        "ID"          RAW(16)        NOT NULL,
                        "TYPE"        NVARCHAR2(500) NOT NULL,
                        "CONTENT"     NCLOB          NOT NULL,
                        "OCCURREDON"  TIMESTAMP      NOT NULL,
                        "PROCESSEDON" TIMESTAMP      NULL,
                        "RETRYCOUNT"  NUMBER(10)     DEFAULT 0 NOT NULL,
                        "ERROR"       NCLOB          NULL,
                        CONSTRAINT "PK_OUTBOXMESSAGES" PRIMARY KEY ("ID")
                    )';
            EXCEPTION WHEN OTHERS THEN
                IF SQLCODE != -955 THEN RAISE; END IF;
            END;
            """, ct);

        await db.Database.ExecuteSqlRawAsync("""
            BEGIN
                EXECUTE IMMEDIATE '
                    CREATE INDEX "IX_OUTBOXMESSAGES_PROCESSEDON" ON "OUTBOXMESSAGES" ("PROCESSEDON")';
            EXCEPTION WHEN OTHERS THEN
                IF SQLCODE != -955 AND SQLCODE != -1408 THEN RAISE; END IF;
            END;
            """, ct);

        await db.Database.ExecuteSqlRawAsync("""
            BEGIN
                EXECUTE IMMEDIATE '
                    CREATE TABLE "INBOXMESSAGES" (
                        "EVENTID"     RAW(16)        NOT NULL,
                        "HANDLERNAME" NVARCHAR2(500) NOT NULL,
                        "PROCESSEDON" TIMESTAMP      NOT NULL,
                        CONSTRAINT "PK_INBOXMESSAGES" PRIMARY KEY ("EVENTID", "HANDLERNAME")
                    )';
            EXCEPTION WHEN OTHERS THEN
                IF SQLCODE != -955 THEN RAISE; END IF;
            END;
            """, ct);

        await db.Database.ExecuteSqlRawAsync("""
            BEGIN
                EXECUTE IMMEDIATE '
                    CREATE INDEX "IX_INBOXMESSAGES_PROCESSEDON" ON "INBOXMESSAGES" ("PROCESSEDON")';
            EXCEPTION WHEN OTHERS THEN
                IF SQLCODE != -955 AND SQLCODE != -1408 THEN RAISE; END IF;
            END;
            """, ct);

        _logger.LogDebug("Outbox tables ensured for {Context} (Oracle)", ctx);
    }
}
