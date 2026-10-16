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
        // Earlier initializer versions created quoted PascalCase names, while
        // DatabaseConventions maps PostgreSQL entities and columns to snake_case. Rename the
        // legacy objects in place so pending messages remain visible to EF and the processor.
        // If both layouts exist, stop rather than silently choosing one and stranding messages.
        await db.Database.ExecuteSqlRawAsync("""
            DO $$
            BEGIN
                IF to_regclass('"OutboxMessages"') IS NOT NULL
                   AND to_regclass('outbox_messages') IS NOT NULL THEN
                    RAISE EXCEPTION 'Both legacy and current outbox tables exist; operator reconciliation is required.';
                END IF;

                IF to_regclass('"InboxMessages"') IS NOT NULL
                   AND to_regclass('inbox_messages') IS NOT NULL THEN
                    RAISE EXCEPTION 'Both legacy and current inbox tables exist; operator reconciliation is required.';
                END IF;

                IF to_regclass('"OutboxMessages"') IS NOT NULL THEN
                    ALTER TABLE "OutboxMessages" RENAME TO outbox_messages;
                END IF;

                IF to_regclass('"InboxMessages"') IS NOT NULL THEN
                    ALTER TABLE "InboxMessages" RENAME TO inbox_messages;
                END IF;

                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema()
                             AND table_name = 'outbox_messages'
                             AND column_name = 'Id') THEN
                    ALTER TABLE outbox_messages RENAME COLUMN "Id" TO id;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema()
                             AND table_name = 'outbox_messages'
                             AND column_name = 'Type') THEN
                    ALTER TABLE outbox_messages RENAME COLUMN "Type" TO type;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema()
                             AND table_name = 'outbox_messages'
                             AND column_name = 'Content') THEN
                    ALTER TABLE outbox_messages RENAME COLUMN "Content" TO content;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema()
                             AND table_name = 'outbox_messages'
                             AND column_name = 'OccurredOn') THEN
                    ALTER TABLE outbox_messages RENAME COLUMN "OccurredOn" TO occurred_on;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema()
                             AND table_name = 'outbox_messages'
                             AND column_name = 'ProcessedOn') THEN
                    ALTER TABLE outbox_messages RENAME COLUMN "ProcessedOn" TO processed_on;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema()
                             AND table_name = 'outbox_messages'
                             AND column_name = 'RetryCount') THEN
                    ALTER TABLE outbox_messages RENAME COLUMN "RetryCount" TO retry_count;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema()
                             AND table_name = 'outbox_messages'
                             AND column_name = 'Error') THEN
                    ALTER TABLE outbox_messages RENAME COLUMN "Error" TO error;
                END IF;

                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema()
                             AND table_name = 'inbox_messages'
                             AND column_name = 'EventId') THEN
                    ALTER TABLE inbox_messages RENAME COLUMN "EventId" TO event_id;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema()
                             AND table_name = 'inbox_messages'
                             AND column_name = 'HandlerName') THEN
                    ALTER TABLE inbox_messages RENAME COLUMN "HandlerName" TO handler_name;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = current_schema()
                             AND table_name = 'inbox_messages'
                             AND column_name = 'ProcessedOn') THEN
                    ALTER TABLE inbox_messages RENAME COLUMN "ProcessedOn" TO processed_on;
                END IF;
            END $$;
            """, ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "outbox_messages" (
                "id"          UUID            NOT NULL,
                "type"        VARCHAR(500)    NOT NULL,
                "content"     TEXT            NOT NULL,
                "occurred_on" TIMESTAMP       NOT NULL,
                "processed_on" TIMESTAMP      NULL,
                "retry_count" INTEGER         NOT NULL DEFAULT 0,
                "error"       TEXT            NULL,
                CONSTRAINT "PK_OutboxMessages" PRIMARY KEY ("id")
            );
            CREATE INDEX IF NOT EXISTS "IX_OutboxMessages_ProcessedOn" ON "outbox_messages" ("processed_on");
            """, ct);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "inbox_messages" (
                "event_id"     UUID            NOT NULL,
                "handler_name" VARCHAR(500)    NOT NULL,
                "processed_on" TIMESTAMP       NOT NULL,
                CONSTRAINT "PK_InboxMessages" PRIMARY KEY ("event_id", "handler_name")
            );
            CREATE INDEX IF NOT EXISTS "IX_InboxMessages_ProcessedOn" ON "inbox_messages" ("processed_on");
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
