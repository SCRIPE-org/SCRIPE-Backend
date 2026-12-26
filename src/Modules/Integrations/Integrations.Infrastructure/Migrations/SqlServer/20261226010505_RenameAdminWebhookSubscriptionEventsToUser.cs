using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.SqlServer
{
    /// <summary>
    /// Rewrites operational-user webhook subscription selectors from <c>admin.*</c> to <c>user.*</c>
    /// while preserving ordering, wildcards, and <c>customer_account.*</c> selectors, and deduplicating
    /// if both legacy and canonical keys exist in the same subscription array.
    /// Historical <c>WebhookDeliveryLogs.EventType</c> rows remain untouched.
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
            if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
                throw new NotSupportedException("This webhook migration requires SqlServer.");

            migrationBuilder.Sql(
                $"""
                IF @@TRANCOUNT = 0 THROW 51203, 'Webhook migration requires a transaction', 1;
                DECLARE @whitespace nvarchar(6) = N' ' + NCHAR(9) + NCHAR(10) + NCHAR(11) + NCHAR(12) + NCHAR(13);
                DECLARE @rows bigint;
                SELECT @rows = COUNT_BIG(*) FROM [integrations].[WebhookSubscriptions] WITH (TABLOCKX, HOLDLOCK);
                IF ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1 OR EXISTS (
                    SELECT 1 FROM sys.security_predicates AS p
                    JOIN sys.security_policies AS s ON s.object_id = p.object_id
                    WHERE p.target_object_id = OBJECT_ID(N'[integrations].[WebhookSubscriptions]')
                      AND (s.is_enabled = 1 OR s.is_schema_bound = 1)
                )
                    THROW 51200, 'Webhook migration requires complete row and security policy visibility', 1;

                IF EXISTS (
                    SELECT 1 FROM [integrations].[WebhookSubscriptions]
                    WHERE [Events] IS NULL OR ISJSON([Events]) <> 1 OR LEFT(TRIM(@whitespace FROM [Events]), 1) <> N'['
                )
                    THROW 51201, 'Webhook events must be a JSON array', 1;

                IF EXISTS (
                    SELECT 1 FROM [integrations].[WebhookSubscriptions] AS s
                    CROSS APPLY OPENJSON(s.[Events]) AS j
                    WHERE j.[type] <> 1
                )
                    THROW 51202, 'Webhook events must be strings', 1;

                ;WITH classified AS (
                    SELECT s.[Id],
                           CONVERT(int, j.[key]) AS ordinal,
                           CASE WHEN f.is_source = 1 THEN N'{target}.' + k.action_name ELSE j.[value] END AS mapped_key,
                           k.action_name,
                           f.is_source
                    FROM [integrations].[WebhookSubscriptions] AS s
                    CROSS APPLY OPENJSON(s.[Events]) AS j
                    CROSS APPLY (
                        SELECT LOWER(TRIM(@whitespace FROM j.[value]) COLLATE Latin1_General_100_BIN2) AS normalized
                    ) AS n
                    OUTER APPLY (
                        SELECT actions.action_name
                        FROM (VALUES (N'created'), (N'updated'), (N'deleted'), (N'blocked'), (N'unblocked'), (N'invited')) AS actions(action_name)
                        WHERE n.normalized IN (N'admin.' + actions.action_name, N'user.' + actions.action_name)
                    ) AS k
                    CROSS APPLY (
                        SELECT CASE WHEN k.action_name IS NOT NULL
                                     AND j.[value] COLLATE Latin1_General_100_BIN2 = N'{source}.' + k.action_name
                                     AND DATALENGTH(j.[value]) = DATALENGTH(N'{source}.' + k.action_name)
                                    THEN 1 ELSE 0 END AS is_source
                    ) AS f
                ),
                deduped AS (
                    SELECT [Id],
                           ordinal,
                           mapped_key,
                           is_source,
                           CASE WHEN action_name IS NOT NULL
                                THEN ROW_NUMBER() OVER (PARTITION BY [Id], mapped_key COLLATE Latin1_General_100_BIN2 ORDER BY ordinal)
                                ELSE 1 END AS rn
                    FROM classified
                ),
                rebuilt AS (
                    SELECT [Id],
                           N'[' + STRING_AGG(
                               CASE WHEN rn = 1 THEN N'"' + REPLACE(STRING_ESCAPE(mapped_key, 'json'), N'\/', N'/') + N'"' END,
                               N','
                           ) WITHIN GROUP (ORDER BY ordinal) + N']' AS moved,
                           SUM(is_source) AS matched,
                           SUM(CASE WHEN rn > 1 THEN 1 ELSE 0 END) AS deduped_count
                    FROM deduped
                    GROUP BY [Id]
                )
                SELECT [Id], moved, matched, deduped_count
                INTO #webhook_user_cutover
                FROM rebuilt
                WHERE matched > 0 OR deduped_count > 0;

                IF EXISTS (
                    SELECT 1 FROM #webhook_user_cutover
                    WHERE moved IS NULL OR DATALENGTH(moved) > 8000
                )
                    THROW 51204, 'Oversized webhook selection', 1;

                UPDATE s SET [Events] = c.moved
                FROM [integrations].[WebhookSubscriptions] AS s
                JOIN #webhook_user_cutover AS c ON c.[Id] = s.[Id];

                DROP TABLE #webhook_user_cutover;
                """
            );
        }
    }
}
