using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.SqlServer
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
            if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
                throw new System.NotSupportedException("This key migration requires SqlServer.");

            migrationBuilder.Sql(
                $"""
                -- Keep the checked projection until the final write. The EF transaction owns this lock.
                IF @@TRANCOUNT = 0 THROW 51003, 'Webhook migration requires a transaction', 1;
                DECLARE @whitespace nvarchar(6) = N' ' + NCHAR(9) + NCHAR(10) + NCHAR(11) + NCHAR(12) + NCHAR(13);
                DECLARE @rows bigint;
                SELECT @rows = COUNT_BIG(*) FROM [integrations].[WebhookSubscriptions] WITH (TABLOCKX, HOLDLOCK);
                IF ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1 OR EXISTS (
                    SELECT 1 FROM sys.security_predicates AS p
                    JOIN sys.security_policies AS s ON s.object_id = p.object_id
                    WHERE p.target_object_id = OBJECT_ID(N'[integrations].[WebhookSubscriptions]') AND s.is_enabled = 1
                )
                    THROW 51000, 'Webhook migration requires complete row and security policy visibility', 1;

                IF EXISTS (
                    SELECT 1 FROM [integrations].[WebhookSubscriptions]
                    WHERE [Events] IS NULL OR ISJSON([Events]) <> 1 OR LEFT(TRIM(@whitespace FROM [Events]), 1) <> N'['
                )
                    THROW 51001, 'Webhook events must be a JSON array', 1;

                DECLARE @candidates TABLE (
                    id uniqueidentifier PRIMARY KEY,
                    moved nvarchar(max),
                    invalid int NOT NULL,
                    matched int NOT NULL,
                    selected_count int NOT NULL,
                    distinct_keys int NOT NULL
                );

                INSERT INTO @candidates (id, moved, invalid, matched, selected_count, distinct_keys)
                SELECT s.[Id],
                       N'[' + STRING_AGG(
                           N'"' + REPLACE(STRING_ESCAPE(
                               CASE WHEN f.is_source = 1 THEN N'{target}.' + k.action_name ELSE j.[value] END, 'json'
                           ), N'\/', N'/') + N'"', N','
                       ) WITHIN GROUP (ORDER BY CONVERT(int, j.[key])) + N']',
                       MAX(CASE WHEN j.[type] <> 1
                                 OR (k.action_name IS NOT NULL AND f.is_source = 0 AND f.is_account = 0)
                                THEN 1 ELSE 0 END),
                       SUM(f.is_source),
                       COUNT(k.action_name),
                       COUNT(DISTINCT k.action_name)
                FROM [integrations].[WebhookSubscriptions] AS s
                CROSS APPLY OPENJSON(s.[Events]) AS j
                CROSS APPLY (
                    SELECT LOWER(TRIM(@whitespace FROM j.[value]) COLLATE Latin1_General_100_BIN2) AS normalized
                ) AS n
                OUTER APPLY (
                    SELECT actions.action_name
                    FROM (VALUES (N'created'), (N'updated'), (N'deleted'), (N'blocked'), (N'unblocked'), (N'invited')) AS actions(action_name)
                    WHERE n.normalized IN (N'user.' + actions.action_name, N'customer_account.' + actions.action_name)
                ) AS k
                CROSS APPLY (
                    -- Even binary SQL comparisons ignore trailing spaces. Check the UTF-16 length too.
                    SELECT CASE WHEN j.[value] COLLATE Latin1_General_100_BIN2 = N'{source}.' + k.action_name
                                     AND DATALENGTH(j.[value]) = DATALENGTH(N'{source}.' + k.action_name)
                                THEN 1 ELSE 0 END AS is_source,
                           CASE WHEN j.[value] COLLATE Latin1_General_100_BIN2 = N'customer_account.' + k.action_name
                                     AND DATALENGTH(j.[value]) = DATALENGTH(N'customer_account.' + k.action_name)
                                THEN 1 ELSE 0 END AS is_account
                ) AS f
                GROUP BY s.[Id];

                IF EXISTS (
                    SELECT 1 FROM @candidates
                    WHERE invalid <> 0 OR selected_count <> distinct_keys
                       OR (matched > 0 AND (moved IS NULL OR DATALENGTH(moved) > 8000))
                )
                    THROW 51002, 'Occupied, duplicate, malformed or oversized webhook selection', 1;

                UPDATE s SET [Events] = c.moved
                FROM [integrations].[WebhookSubscriptions] AS s
                JOIN @candidates AS c ON c.id = s.[Id]
                WHERE c.matched > 0;
                """
            );
        }
    }
}
