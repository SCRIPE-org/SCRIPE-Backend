using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountIntegrationsKeys : Migration
    {
        // The application may already have saved canonical customer selectors before Up.
        // Count both spellings per action, but rewrite only the source. Down requires a vacant
        // legacy namespace and restores every customer selector for the old publisher.
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "user", "customer_account");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "customer_account", "user");

        private static void Move(MigrationBuilder migrationBuilder, string source, string target)
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
                throw new System.NotSupportedException("This key migration requires PostgreSQL.");

            // Rebuild only affected arrays. Preserve order, wildcard selectors and unrelated events.
            // The same projection drives the capacity guard and the write under a single table lock.
            var projection = $"""
                SELECT s.id,
                       '[' || string_agg(to_json(
                           CASE WHEN is_source THEN '{target}.' || split_part(event_key, '.', 2)
                                ELSE event_key END
                       )::text, ',' ORDER BY ordinal) || ']' AS moved,
                       bool_or(jsonb_typeof(item) <> 'string'
                           OR (action_name IS NOT NULL AND NOT is_source
                               AND event_key <> 'customer_account.' || action_name)) AS invalid,
                       count(*) FILTER (WHERE is_source) AS matched,
                       count(action_name) AS selected_count,
                       count(DISTINCT action_name) AS distinct_keys
                FROM integrations.webhook_subscriptions AS s
                CROSS JOIN LATERAL jsonb_array_elements(s.events::jsonb) WITH ORDINALITY AS a(item, ordinal)
                CROSS JOIN LATERAL (SELECT a.item #>> ARRAY[]::text[] AS event_key) AS k
                CROSS JOIN LATERAL (
                    SELECT lower(btrim(event_key, E' \t\r\n\f' || chr(11))) AS normalized
                ) AS n
                CROSS JOIN LATERAL (
                    SELECT CASE WHEN normalized ~ '^(user|customer_account)[.](created|updated|deleted|blocked|unblocked|invited)$'
                                THEN split_part(normalized, '.', 2) END AS action_name
                ) AS actions
                CROSS JOIN LATERAL (
                    SELECT action_name IS NOT NULL AND event_key = normalized
                           AND split_part(event_key, '.', 1) = '{source}' AS is_source
                ) AS flags
                GROUP BY s.id
                """;
            migrationBuilder.Sql(
                $"""
                LOCK TABLE integrations.webhook_subscriptions IN SHARE ROW EXCLUSIVE MODE;
                DO $subscriptions$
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
                        WHERE invalid OR selected_count <> distinct_keys
                           OR (matched > 0 AND char_length(moved) > 4000)
                    ) THEN
                        RAISE EXCEPTION 'Occupied, duplicate, malformed or oversized webhook selection';
                    END IF;

                    UPDATE integrations.webhook_subscriptions AS current_row
                    SET events = candidates.moved
                    FROM ({projection}) AS candidates
                    WHERE current_row.id = candidates.id AND candidates.matched > 0;
                END
                $subscriptions$;
                """
            );
        }
    }
}
