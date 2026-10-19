using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql;

/// <summary>
/// Moves the PostgreSQL-owned outbox and inbox tables into the Identity schema without losing
/// pending events or consumer deduplication history. If an earlier application start already
/// provisioned empty destination tables, compatible rows are merged before the legacy tables are
/// removed. Conflicting outbox payloads fail the migration so an operator can reconcile them.
/// </summary>
[DbContext(typeof(PostgreSqlIdentityDbContext))]
[Migration("20261016145600_PreserveOutboxInboxDuringSchemaPartitioning")]
public sealed class PreserveOutboxInboxDuringSchemaPartitioning : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE SCHEMA IF NOT EXISTS identity;");
        migrationBuilder.Sql(NormalizeLegacyPublicTablesSql);
        migrationBuilder.Sql(UpOutboxSql);
        migrationBuilder.Sql(UpInboxSql);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(DownInboxSql);
        migrationBuilder.Sql(DownOutboxSql);
    }

    private const string UpOutboxSql = """
        DO $$
        BEGIN
            IF to_regclass('public.outbox_messages') IS NOT NULL THEN
                IF to_regclass('identity.outbox_messages') IS NULL THEN
                    ALTER TABLE public.outbox_messages SET SCHEMA identity;
                ELSE
                    IF EXISTS (
                        SELECT 1
                        FROM public.outbox_messages AS source
                        JOIN identity.outbox_messages AS target ON target.id = source.id
                        WHERE ROW(source.type, source.content, source.occurred_on,
                                  source.processed_on, source.retry_count, source.error)
                              IS DISTINCT FROM
                              ROW(target.type, target.content, target.occurred_on,
                                  target.processed_on, target.retry_count, target.error)) THEN
                        RAISE EXCEPTION
                            'Conflicting PostgreSQL outbox rows exist in public and identity; operator reconciliation is required.';
                    END IF;

                    INSERT INTO identity.outbox_messages
                        (id, type, content, occurred_on, processed_on, retry_count, error)
                    SELECT id, type, content, occurred_on, processed_on, retry_count, error
                    FROM public.outbox_messages
                    ON CONFLICT (id) DO NOTHING;

                    IF EXISTS (
                        SELECT 1
                        FROM public.outbox_messages AS source
                        LEFT JOIN identity.outbox_messages AS target ON target.id = source.id
                        WHERE target.id IS NULL) THEN
                        RAISE EXCEPTION
                            'PostgreSQL outbox transfer did not preserve every source row.';
                    END IF;

                    DROP TABLE public.outbox_messages;
                END IF;
            END IF;

            IF to_regclass('identity.outbox_messages') IS NOT NULL THEN
                IF to_regclass('identity."IX_identity_OutboxMessages_ProcessedOn"') IS NULL
                   AND to_regclass('identity."IX_OutboxMessages_ProcessedOn"') IS NOT NULL THEN
                    ALTER INDEX identity."IX_OutboxMessages_ProcessedOn"
                        RENAME TO "IX_identity_OutboxMessages_ProcessedOn";
                END IF;
            END IF;
        END $$;
        """;

    private const string NormalizeLegacyPublicTablesSql = """
        DO $$
        BEGIN
            IF to_regclass('public."OutboxMessages"') IS NOT NULL THEN
                IF to_regclass('public.outbox_messages') IS NOT NULL THEN
                    RAISE EXCEPTION
                        'Both legacy and current PostgreSQL outbox tables exist in public; operator reconciliation is required.';
                END IF;
                ALTER TABLE public."OutboxMessages" RENAME TO outbox_messages;
            END IF;

            IF to_regclass('public.outbox_messages') IS NOT NULL THEN
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'outbox_messages' AND column_name = 'Id') THEN
                    ALTER TABLE public.outbox_messages RENAME COLUMN "Id" TO id;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'outbox_messages' AND column_name = 'Type') THEN
                    ALTER TABLE public.outbox_messages RENAME COLUMN "Type" TO type;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'outbox_messages' AND column_name = 'Content') THEN
                    ALTER TABLE public.outbox_messages RENAME COLUMN "Content" TO content;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'outbox_messages' AND column_name = 'OccurredOn') THEN
                    ALTER TABLE public.outbox_messages RENAME COLUMN "OccurredOn" TO occurred_on;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'outbox_messages' AND column_name = 'ProcessedOn') THEN
                    ALTER TABLE public.outbox_messages RENAME COLUMN "ProcessedOn" TO processed_on;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'outbox_messages' AND column_name = 'RetryCount') THEN
                    ALTER TABLE public.outbox_messages RENAME COLUMN "RetryCount" TO retry_count;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'outbox_messages' AND column_name = 'Error') THEN
                    ALTER TABLE public.outbox_messages RENAME COLUMN "Error" TO error;
                END IF;
            END IF;

            IF to_regclass('public."InboxMessages"') IS NOT NULL THEN
                IF to_regclass('public.inbox_messages') IS NOT NULL THEN
                    RAISE EXCEPTION
                        'Both legacy and current PostgreSQL inbox tables exist in public; operator reconciliation is required.';
                END IF;
                ALTER TABLE public."InboxMessages" RENAME TO inbox_messages;
            END IF;

            IF to_regclass('public.inbox_messages') IS NOT NULL THEN
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'inbox_messages' AND column_name = 'EventId') THEN
                    ALTER TABLE public.inbox_messages RENAME COLUMN "EventId" TO event_id;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'inbox_messages' AND column_name = 'HandlerName') THEN
                    ALTER TABLE public.inbox_messages RENAME COLUMN "HandlerName" TO handler_name;
                END IF;
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'inbox_messages' AND column_name = 'ProcessedOn') THEN
                    ALTER TABLE public.inbox_messages RENAME COLUMN "ProcessedOn" TO processed_on;
                END IF;
            END IF;
        END $$;
        """;

    private const string UpInboxSql = """
        DO $$
        BEGIN
            IF to_regclass('public.inbox_messages') IS NOT NULL THEN
                IF to_regclass('identity.inbox_messages') IS NULL THEN
                    ALTER TABLE public.inbox_messages SET SCHEMA identity;
                ELSE
                    INSERT INTO identity.inbox_messages (event_id, handler_name, processed_on)
                    SELECT event_id, handler_name, processed_on
                    FROM public.inbox_messages
                    ON CONFLICT (event_id, handler_name) DO NOTHING;

                    IF EXISTS (
                        SELECT 1
                        FROM public.inbox_messages AS source
                        LEFT JOIN identity.inbox_messages AS target
                          ON target.event_id = source.event_id
                         AND target.handler_name = source.handler_name
                        WHERE target.event_id IS NULL) THEN
                        RAISE EXCEPTION
                            'PostgreSQL inbox transfer did not preserve every source deduplication row.';
                    END IF;

                    DROP TABLE public.inbox_messages;
                END IF;
            END IF;

            IF to_regclass('identity.inbox_messages') IS NOT NULL THEN
                IF to_regclass('identity."IX_identity_InboxMessages_ProcessedOn"') IS NULL
                   AND to_regclass('identity."IX_InboxMessages_ProcessedOn"') IS NOT NULL THEN
                    ALTER INDEX identity."IX_InboxMessages_ProcessedOn"
                        RENAME TO "IX_identity_InboxMessages_ProcessedOn";
                END IF;
            END IF;
        END $$;
        """;

    private const string DownInboxSql = """
        DO $$
        BEGIN
            IF to_regclass('identity.inbox_messages') IS NOT NULL THEN
                IF to_regclass('public.inbox_messages') IS NOT NULL THEN
                    RAISE EXCEPTION
                        'Cannot move Identity inbox history back to public because that table already exists.';
                END IF;
                IF to_regclass('identity."IX_identity_InboxMessages_ProcessedOn"') IS NOT NULL THEN
                    ALTER INDEX identity."IX_identity_InboxMessages_ProcessedOn"
                        RENAME TO "IX_InboxMessages_ProcessedOn";
                END IF;
                ALTER TABLE identity.inbox_messages SET SCHEMA public;
            END IF;
        END $$;
        """;

    private const string DownOutboxSql = """
        DO $$
        BEGIN
            IF to_regclass('identity.outbox_messages') IS NOT NULL THEN
                IF to_regclass('public.outbox_messages') IS NOT NULL THEN
                    RAISE EXCEPTION
                        'Cannot move Identity outbox history back to public because that table already exists.';
                END IF;
                IF to_regclass('identity."IX_identity_OutboxMessages_ProcessedOn"') IS NOT NULL THEN
                    ALTER INDEX identity."IX_identity_OutboxMessages_ProcessedOn"
                        RENAME TO "IX_OutboxMessages_ProcessedOn";
                END IF;
                ALTER TABLE identity.outbox_messages SET SCHEMA public;
            END IF;
        END $$;
        """;
}
