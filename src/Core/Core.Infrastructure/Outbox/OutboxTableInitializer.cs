// EF1002: only schema identifiers are interpolated; they are validated by SqlIdentifier.Require (DDL identifiers cannot be parameterized).
#pragma warning disable EF1002
using System.Data;
using System.Data.Common;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Outbox;

/// <summary>
/// Startup hosted service that ensures OutboxMessages and InboxMessages tables exist
/// for registered contexts that do not include those tables in their EF migrations.
/// The default module configuration delegates this provisioning to the initializer,
/// which uses provider-aware, idempotent DDL for each context's own database or schema.
/// Contexts that explicitly include the tables in their migrations are skipped.
/// </summary>
public class OutboxTableInitializer : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OutboxContextRegistry _registry;
    private readonly ILogger<OutboxTableInitializer> _logger;
    private readonly DatabaseOptions? _databaseOptions;

    public OutboxTableInitializer(
        IServiceScopeFactory scopeFactory,
        OutboxContextRegistry registry,
        ILogger<OutboxTableInitializer> logger,
        IOptions<DatabaseOptions>? databaseOptions = null
    )
    {
        _scopeFactory = scopeFactory;
        _registry = registry;
        _logger = logger;
        _databaseOptions = databaseOptions?.Value;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var contextType in _registry.ContextTypes)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var dbContext = (BaseDbContext)
                    scope.ServiceProvider.GetRequiredService(contextType);

                // When the context owns outbox migrations (explicitly via IncludeOutboxInMigrations or
                // because its EF Core migrations include OutboxMessage), skip pre-creating tables to avoid
                // colliding with initial migrations (e.g., PostgreSQL 42P07 relation already exists).
                var migrationOwned =
                    dbContext.OwnsOutboxMigrations
                    || (
                        dbContext.Database.IsRelational()
                        && dbContext.Database.GetMigrations().Any()
                        && dbContext
                            .GetInfrastructure()
                            .GetService<IDesignTimeModel>()
                            ?.Model.FindEntityType(typeof(OutboxMessage))
                            ?.IsTableExcludedFromMigrations() != true
                    );
                if (migrationOwned)
                {
                    _logger.LogDebug(
                        "Skipping outbox table initialization for {ContextType}; schema is migration-owned.",
                        contextType.Name
                    );
                    continue;
                }

                await EnsureTablesAsync(dbContext, contextType.Name, cancellationToken);
            }
            catch (Exception ex) when (BaseDbContext.IsLeastPrivilegeDdlDenied(ex))
            {
                _logger.LogInformation(
                    "Skipping runtime outbox DDL for {ContextType}: runtime role is least-privilege and Database:MigrationConnectionString is not configured. Ensure outbox tables via migrations.",
                    contextType.Name
                );
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Could not ensure outbox tables for {ContextType}. "
                        + "Tables will be created by migrations or on next startup.",
                    contextType.Name
                );
            }
        }
    }

    /// <summary>
    /// Explicitly provisions outbox and inbox tables across all registered context schemas.
    /// Can be invoked directly during pre-seeding or CLI seed execution.
    /// </summary>
    public async Task EnsureAllTablesAsync(CancellationToken cancellationToken = default)
    {
        await StartAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task EnsureTablesAsync(
        BaseDbContext dbContext,
        string contextName,
        CancellationToken ct
    )
    {
        var providerName = dbContext.Database.ProviderName ?? string.Empty;
        var schema = dbContext.Model.FindEntityType(typeof(OutboxMessage))?.GetSchema()
            ?? dbContext.Model.GetDefaultSchema();

        if (providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            await EnsureSqlServerTablesAsync(dbContext, contextName, schema, ct);
        }
        else if (
            providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
            || providerName.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase)
        )
        {
            await EnsurePostgreSqlTablesAsync(dbContext, contextName, schema, ct);
        }
        else if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
        {
            await EnsureOracleTablesAsync(dbContext, contextName, schema, ct);
        }
        else
        {
            _logger.LogWarning(
                "Unknown database provider '{Provider}' for {Context}. Skipping outbox table initialization.",
                providerName,
                contextName
            );
        }
    }

    private async Task ExecuteDdlAsync(
        BaseDbContext db,
        DatabaseProvider provider,
        string sql,
        CancellationToken ct
    )
    {
        var moduleName = db.ResolvedModuleName;
        var effectiveOptions = _databaseOptions ?? db.ResolvedDatabaseOptions;
        var migrationConnStr = effectiveOptions.GetMigrationConnectionString(moduleName);
        var runtimeConnStr = db.Database.GetConnectionString()
            ?? effectiveOptions.GetConnectionString(moduleName);

        if (
            !string.IsNullOrWhiteSpace(migrationConnStr)
            && !string.Equals(migrationConnStr, runtimeConnStr, StringComparison.Ordinal)
        )
        {
            await using var conn = RlsPolicyProvisioner.CreatePrivilegedConnection(
                provider,
                migrationConnStr
            );
            await conn.OpenAsync(ct);
            await using var cmd = conn.CreateCommand();
            cmd.CommandType = CommandType.Text;
            cmd.CommandText = sql;
            await cmd.ExecuteNonQueryAsync(ct);
            return;
        }

        await db.Database.ExecuteSqlRawAsync(sql, ct);
    }

    private async Task EnsureSqlServerTablesAsync(
        BaseDbContext db,
        string ctx,
        string? schema,
        CancellationToken ct
    )
    {
        var schemaName = SqlIdentifier.Require(schema ?? "dbo");

        await ExecuteDdlAsync(
            db,
            DatabaseProvider.SqlServer,
            $"""
            IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = '{schemaName}')
            BEGIN
                EXEC('CREATE SCHEMA [{schemaName}]');
            END
            """,
            ct
        );

        await ExecuteDdlAsync(
            db,
            DatabaseProvider.SqlServer,
            $"""
            IF OBJECT_ID('[{schemaName}].[OutboxMessages]', 'U') IS NULL
            BEGIN
                CREATE TABLE [{schemaName}].[OutboxMessages] (
                    [Id]          UNIQUEIDENTIFIER NOT NULL,
                    [Type]        NVARCHAR(500)    NOT NULL,
                    [Content]     NVARCHAR(MAX)    NOT NULL,
                    [OccurredOn]  DATETIME2        NOT NULL,
                    [ProcessedOn] DATETIME2        NULL,
                    [RetryCount]  INT              NOT NULL DEFAULT 0,
                    [Error]       NVARCHAR(MAX)    NULL,
                    CONSTRAINT [PK_{schemaName}_OutboxMessages] PRIMARY KEY ([Id])
                );
                CREATE INDEX [IX_{schemaName}_OutboxMessages_ProcessedOn] ON [{schemaName}].[OutboxMessages] ([ProcessedOn]);
            END
            """,
            ct
        );

        await ExecuteDdlAsync(
            db,
            DatabaseProvider.SqlServer,
            $"""
            IF OBJECT_ID('[{schemaName}].[InboxMessages]', 'U') IS NULL
            BEGIN
                CREATE TABLE [{schemaName}].[InboxMessages] (
                    [EventId]     UNIQUEIDENTIFIER NOT NULL,
                    [HandlerName] NVARCHAR(500)    NOT NULL,
                    [ProcessedOn] DATETIME2        NOT NULL,
                    CONSTRAINT [PK_{schemaName}_InboxMessages] PRIMARY KEY ([EventId], [HandlerName])
                );
                CREATE INDEX [IX_{schemaName}_InboxMessages_ProcessedOn] ON [{schemaName}].[InboxMessages] ([ProcessedOn]);
            END
            """,
            ct
        );

        _logger.LogDebug(
            "Outbox tables ensured for {Context} in schema '{Schema}' (SqlServer)",
            ctx,
            schemaName
        );
    }

    private async Task EnsurePostgreSqlTablesAsync(
        BaseDbContext db,
        string ctx,
        string? schema,
        CancellationToken ct
    )
    {
        var schemaName = SqlIdentifier.Require(
            !string.IsNullOrWhiteSpace(schema) ? schema : "public"
        );
        var tableQualifier = $"\"{schemaName}\".";
        var indexPrefix = $"IX_{schemaName}_";

        if (!string.IsNullOrWhiteSpace(schema))
        {
            await ExecuteDdlAsync(
                db,
                DatabaseProvider.PostgreSql,
                $"CREATE SCHEMA IF NOT EXISTS \"{schemaName}\";",
                ct
            );
        }

        // Rename legacy PascalCase tables/columns if they exist in the target schema
        await ExecuteDdlAsync(
            db,
            DatabaseProvider.PostgreSql,
            $"""
            DO $$
            BEGIN
                IF to_regclass('"{schemaName}"."OutboxMessages"') IS NOT NULL
                   AND to_regclass('"{schemaName}"."outbox_messages"') IS NOT NULL THEN
                    RAISE EXCEPTION 'Both legacy and current outbox tables exist in schema %; operator reconciliation is required.', '{schemaName}';
                END IF;

                IF to_regclass('"{schemaName}"."InboxMessages"') IS NOT NULL
                   AND to_regclass('"{schemaName}"."inbox_messages"') IS NOT NULL THEN
                    RAISE EXCEPTION 'Both legacy and current inbox tables exist in schema %; operator reconciliation is required.', '{schemaName}';
                END IF;

                IF to_regclass('"{schemaName}"."OutboxMessages"') IS NOT NULL THEN
                    ALTER TABLE "{schemaName}"."OutboxMessages" RENAME TO outbox_messages;
                END IF;

                IF to_regclass('"{schemaName}"."InboxMessages"') IS NOT NULL THEN
                    ALTER TABLE "{schemaName}"."InboxMessages" RENAME TO inbox_messages;
                END IF;

                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = '{schemaName}'
                             AND table_name = 'outbox_messages'
                             AND column_name = 'Id') THEN
                    ALTER TABLE {tableQualifier}"outbox_messages" RENAME COLUMN "Id" TO id;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = '{schemaName}'
                             AND table_name = 'outbox_messages'
                             AND column_name = 'Type') THEN
                    ALTER TABLE {tableQualifier}"outbox_messages" RENAME COLUMN "Type" TO type;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = '{schemaName}'
                             AND table_name = 'outbox_messages'
                             AND column_name = 'Content') THEN
                    ALTER TABLE {tableQualifier}"outbox_messages" RENAME COLUMN "Content" TO content;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = '{schemaName}'
                             AND table_name = 'outbox_messages'
                             AND column_name = 'OccurredOn') THEN
                    ALTER TABLE {tableQualifier}"outbox_messages" RENAME COLUMN "OccurredOn" TO occurred_on;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = '{schemaName}'
                             AND table_name = 'outbox_messages'
                             AND column_name = 'ProcessedOn') THEN
                    ALTER TABLE {tableQualifier}"outbox_messages" RENAME COLUMN "ProcessedOn" TO processed_on;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = '{schemaName}'
                             AND table_name = 'outbox_messages'
                             AND column_name = 'RetryCount') THEN
                    ALTER TABLE {tableQualifier}"outbox_messages" RENAME COLUMN "RetryCount" TO retry_count;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = '{schemaName}'
                             AND table_name = 'outbox_messages'
                             AND column_name = 'Error') THEN
                    ALTER TABLE {tableQualifier}"outbox_messages" RENAME COLUMN "Error" TO error;
                END IF;

                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = '{schemaName}'
                             AND table_name = 'inbox_messages'
                             AND column_name = 'EventId') THEN
                    ALTER TABLE {tableQualifier}"inbox_messages" RENAME COLUMN "EventId" TO event_id;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = '{schemaName}'
                             AND table_name = 'inbox_messages'
                             AND column_name = 'HandlerName') THEN
                    ALTER TABLE {tableQualifier}"inbox_messages" RENAME COLUMN "HandlerName" TO handler_name;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns
                           WHERE table_schema = '{schemaName}'
                             AND table_name = 'inbox_messages'
                             AND column_name = 'ProcessedOn') THEN
                    ALTER TABLE {tableQualifier}"inbox_messages" RENAME COLUMN "ProcessedOn" TO processed_on;
                END IF;
            END $$;
            """,
            ct
        );

        await ExecuteDdlAsync(
            db,
            DatabaseProvider.PostgreSql,
            $"""
            CREATE TABLE IF NOT EXISTS {tableQualifier}"outbox_messages" (
                "id"           UUID            NOT NULL,
                "type"         VARCHAR(500)    NOT NULL,
                "content"      TEXT            NOT NULL,
                "occurred_on"  TIMESTAMP WITH TIME ZONE NOT NULL,
                "processed_on" TIMESTAMP WITH TIME ZONE NULL,
                "retry_count"  INTEGER         NOT NULL DEFAULT 0,
                "error"        TEXT            NULL,
                CONSTRAINT "PK_{schemaName}_OutboxMessages" PRIMARY KEY ("id")
            );
            CREATE INDEX IF NOT EXISTS "{indexPrefix}OutboxMessages_ProcessedOn" ON {tableQualifier}"outbox_messages" ("processed_on");
            """,
            ct
        );

        await ExecuteDdlAsync(
            db,
            DatabaseProvider.PostgreSql,
            $"""
            CREATE TABLE IF NOT EXISTS {tableQualifier}"inbox_messages" (
                "event_id"     UUID            NOT NULL,
                "handler_name" VARCHAR(500)    NOT NULL,
                "processed_on" TIMESTAMP WITH TIME ZONE NOT NULL,
                CONSTRAINT "PK_{schemaName}_InboxMessages" PRIMARY KEY ("event_id", "handler_name")
            );
            CREATE INDEX IF NOT EXISTS "{indexPrefix}InboxMessages_ProcessedOn" ON {tableQualifier}"inbox_messages" ("processed_on");
            """,
            ct
        );

        _logger.LogDebug(
            "Outbox tables ensured for {Context} in schema '{Schema}' (PostgreSql)",
            ctx,
            schemaName
        );
    }

    private async Task EnsureOracleTablesAsync(
        BaseDbContext db,
        string ctx,
        string? schema,
        CancellationToken ct
    )
    {
        schema = SqlIdentifier.RequireOptional(schema);
        var schemaClause = !string.IsNullOrWhiteSpace(schema) ? $"\"{schema}\"." : string.Empty;
        var schemaPrefix = !string.IsNullOrWhiteSpace(schema) ? $"{schema}_" : string.Empty;

        // Oracle: use EXECUTE IMMEDIATE with exception handling for IF NOT EXISTS
        await ExecuteDdlAsync(
            db,
            DatabaseProvider.Oracle,
            $"""
            BEGIN
                EXECUTE IMMEDIATE '
                    CREATE TABLE {schemaClause}"OUTBOX_MESSAGES" (
                        "ID"          RAW(16)        NOT NULL,
                        "TYPE"        VARCHAR2(500)  NOT NULL,
                        "CONTENT"     CLOB           NOT NULL,
                        "OCCURRED_ON" TIMESTAMP      NOT NULL,
                        "PROCESSED_ON" TIMESTAMP     NULL,
                        "RETRY_COUNT" NUMBER(10)     DEFAULT 0 NOT NULL,
                        "ERROR"       CLOB           NULL,
                        CONSTRAINT "PK_{schemaPrefix}OUTBOX_MESSAGES" PRIMARY KEY ("ID")
                    )';
            EXCEPTION WHEN OTHERS THEN
                IF SQLCODE != -955 THEN RAISE; END IF;
            END;
            """,
            ct
        );

        await ExecuteDdlAsync(
            db,
            DatabaseProvider.Oracle,
            $"""
            BEGIN
                EXECUTE IMMEDIATE '
                    CREATE INDEX "IX_{schemaPrefix}OUTBOX_PROC" ON {schemaClause}"OUTBOX_MESSAGES" ("PROCESSED_ON")';
            EXCEPTION WHEN OTHERS THEN
                IF SQLCODE != -955 AND SQLCODE != -1408 THEN RAISE; END IF;
            END;
            """,
            ct
        );

        await ExecuteDdlAsync(
            db,
            DatabaseProvider.Oracle,
            $"""
            BEGIN
                EXECUTE IMMEDIATE '
                    CREATE TABLE {schemaClause}"INBOX_MESSAGES" (
                        "EVENT_ID"    RAW(16)        NOT NULL,
                        "HANDLER_NAME" VARCHAR2(500)  NOT NULL,
                        "PROCESSED_ON" TIMESTAMP     NOT NULL,
                        CONSTRAINT "PK_{schemaPrefix}INBOX_MESSAGES" PRIMARY KEY ("EVENT_ID", "HANDLER_NAME")
                    )';
            EXCEPTION WHEN OTHERS THEN
                IF SQLCODE != -955 THEN RAISE; END IF;
            END;
            """,
            ct
        );

        await ExecuteDdlAsync(
            db,
            DatabaseProvider.Oracle,
            $"""
            BEGIN
                EXECUTE IMMEDIATE '
                    CREATE INDEX "IX_{schemaPrefix}INBOX_PROC" ON {schemaClause}"INBOX_MESSAGES" ("PROCESSED_ON")';
            EXCEPTION WHEN OTHERS THEN
                IF SQLCODE != -955 AND SQLCODE != -1408 THEN RAISE; END IF;
            END;
            """,
            ct
        );

        _logger.LogDebug(
            "Outbox tables ensured for {Context} in schema '{Schema}' (Oracle)",
            ctx,
            schema ?? "default"
        );
    }
}
