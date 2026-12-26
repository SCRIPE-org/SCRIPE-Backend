using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.PostgreSql
{
    /// <summary>
    /// Rewrites operational-user webhook subscription selectors from <c>admin.*</c> to <c>user.*</c>
    /// while preserving ordering, wildcards, and <c>customer_account.*</c> selectors, and deduplicating
    /// if both legacy and canonical keys exist in the same subscription array.
    /// Historical <c>webhook_delivery_logs.event_type</c> rows remain untouched.
    /// </summary>
    public partial class RenameAdminWebhookSubscriptionEventsToUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "admin", "user");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "user", "admin");

        private static void Move(MigrationBuilder migrationBuilder, string source, string target)
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
                throw new NotSupportedException("This webhook migration requires PostgreSQL.");

            var projection = $"""
                WITH expanded AS (
                    SELECT s.id,
                           a.ordinal,
                           a.item #>> ARRAY[]::text[] AS event_key,
                           jsonb_typeof(a.item) AS item_type,
                           lower(btrim(a.item #>> ARRAY[]::text[], E' \t\r\n\f' || chr(11))) AS normalized
                    FROM integrations.webhook_subscriptions AS s
                    CROSS JOIN LATERAL jsonb_array_elements(s.events::jsonb) WITH ORDINALITY AS a(item, ordinal)
                ),
                classified AS (
                    SELECT id,
                           ordinal,
                           event_key,
                           item_type,
                           CASE WHEN normalized ~ '^(admin|user)[.](created|updated|deleted|blocked|unblocked|invited)$'
                                THEN split_part(normalized, '.', 2) END AS action_name,
                           CASE WHEN item_type = 'string'
                                 AND normalized ~ '^{source}[.](created|updated|deleted|blocked|unblocked|invited)$'
                                 AND event_key = normalized
                                THEN true ELSE false END AS is_source,
                           CASE WHEN item_type = 'string'
                                 AND normalized ~ '^{source}[.](created|updated|deleted|blocked|unblocked|invited)$'
                                 AND event_key = normalized
                                THEN '{target}.' || split_part(event_key, '.', 2)
                                ELSE event_key END AS mapped_key
                    FROM expanded
                ),
                deduped AS (
                    SELECT id,
                           ordinal,
                           mapped_key,
                           item_type,
                           is_source,
                           CASE WHEN action_name IS NOT NULL
                                THEN row_number() OVER (PARTITION BY id, mapped_key ORDER BY ordinal)
                                ELSE 1 END AS rn
                    FROM classified
                )
                SELECT id,
                       '[' || string_agg(to_json(mapped_key)::text, ',' ORDER BY ordinal) FILTER (WHERE rn = 1) || ']' AS moved,
                       bool_or(item_type <> 'string') AS invalid,
                       count(*) FILTER (WHERE is_source) AS matched,
                       count(*) FILTER (WHERE rn > 1) AS deduped_count
                FROM deduped
                GROUP BY id
                """;

            migrationBuilder.Sql(
                $"""
                LOCK TABLE integrations.webhook_subscriptions IN SHARE ROW EXCLUSIVE MODE;
                DO $webhook_user_cutover$
                BEGIN
                    IF row_security_active('integrations.webhook_subscriptions') THEN
                        RAISE EXCEPTION 'Webhook migration requires complete row visibility';
                    END IF;

                    IF EXISTS (
                        SELECT 1 FROM integrations.webhook_subscriptions
                        WHERE jsonb_typeof(events::jsonb) IS DISTINCT FROM 'array'
                    ) THEN
                        RAISE EXCEPTION 'Webhook events must be a JSON array';
                    END IF;

                    IF EXISTS (
                        SELECT 1 FROM ({projection}) AS candidates
                        WHERE invalid
                           OR ((matched > 0 OR deduped_count > 0) AND char_length(moved) > 4000)
                    ) THEN
                        RAISE EXCEPTION 'Malformed or oversized webhook selection';
                    END IF;

                    UPDATE integrations.webhook_subscriptions AS current_row
                    SET events = candidates.moved
                    FROM ({projection}) AS candidates
                    WHERE current_row.id = candidates.id
                      AND (candidates.matched > 0 OR candidates.deduped_count > 0);
                END
                $webhook_user_cutover$;
                """
            );
        }
    }
}
