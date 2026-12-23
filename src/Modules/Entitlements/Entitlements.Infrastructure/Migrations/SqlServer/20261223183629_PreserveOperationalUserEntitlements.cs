using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PreserveOperationalUserEntitlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "admin",
                "user",
                "Identity.Admins",
                "Identity.Users"
            );

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "user",
                "admin",
                "Identity.Users",
                "Identity.Admins"
            );

        // Even binary SQL Server comparisons pad trailing spaces, so compare lengths too.
        private static string Exact(string column, string key) =>
            $"({column} COLLATE Latin1_General_100_BIN2 = N'{key}' AND DATALENGTH({column}) = DATALENGTH(N'{key}'))";

        private static string Reserved(string column, string source, string target)
        {
            var normalized =
                $"LOWER(TRIM(@whitespace FROM {column}) COLLATE Latin1_General_100_BIN2)";
            return $"({normalized} = LOWER(N'{target}' COLLATE Latin1_General_100_BIN2) OR "
                + $"({normalized} = LOWER(N'{source}' COLLATE Latin1_General_100_BIN2) AND NOT {Exact(column, source)}))";
        }

        private static void Move(
            MigrationBuilder migrationBuilder,
            string source,
            string target,
            string oldFeature,
            string newFeature
        )
        {
            if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            {
                throw new System.NotSupportedException("This key migration requires SqlServer.");
            }

            // Legacy customer quotas also used "user". Require a vacant destination
            // in both directions, even for a tenant without an existing counter.
            migrationBuilder.Sql(
                $"""
                IF @@TRANCOUNT = 0 THROW 51000, 'Key migration requires an active transaction', 1;
                DECLARE @whitespace nvarchar(6) = N' ' + NCHAR(9) + NCHAR(10) + NCHAR(11) + NCHAR(12) + NCHAR(13);
                DECLARE @locked int;
                SELECT TOP (1) @locked = 1 FROM [entitlements].[Features] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [entitlements].[QuotaCounters] WITH (TABLOCKX, HOLDLOCK);
                SELECT TOP (1) @locked = 1 FROM [entitlements].[quota_reservation_leases] WITH (TABLOCKX, HOLDLOCK);
                IF COALESCE(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                   OR EXISTS (
                       SELECT 1 FROM sys.security_predicates AS predicateInfo
                       INNER JOIN sys.security_policies AS policyInfo ON policyInfo.object_id = predicateInfo.object_id
                       WHERE policyInfo.is_enabled = 1 AND predicateInfo.target_object_id IN (
                           OBJECT_ID(N'[entitlements].[Features]'),
                           OBJECT_ID(N'[entitlements].[QuotaCounters]'),
                           OBJECT_ID(N'[entitlements].[quota_reservation_leases]')
                       )
                   )
                    THROW 51001, 'Entitlements key migration requires complete row visibility', 1;

                IF EXISTS (
                    SELECT 1 FROM [entitlements].[Features]
                    WHERE {Reserved("[Name]", oldFeature + ".Enabled", newFeature + ".Enabled")}
                       OR ({Exact(
                    "[Name]",
                    oldFeature + ".Enabled"
                )} AND ([Module] IS NULL OR NOT ({Exact("[Module]", "Identity")})))
                       OR {Reserved(
                    "[Name]",
                    oldFeature + ".MaxPerTenant",
                    newFeature + ".MaxPerTenant"
                )}
                       OR ({Exact(
                    "[Name]",
                    oldFeature + ".MaxPerTenant"
                )} AND ([Module] IS NULL OR NOT ({Exact("[Module]", "Identity")})))
                       OR {Reserved(
                    "[Name]",
                    oldFeature + ".Transfer.Enabled",
                    newFeature + ".Transfer.Enabled"
                )}
                       OR ({Exact(
                    "[Name]",
                    oldFeature + ".Transfer.Enabled"
                )} AND ([Module] IS NULL OR NOT ({Exact("[Module]", "Identity")})))
                       OR {Reserved(
                    "[Name]",
                    oldFeature + ".ResetPassword.Enabled",
                    newFeature + ".ResetPassword.Enabled"
                )}
                       OR ({Exact(
                    "[Name]",
                    oldFeature + ".ResetPassword.Enabled"
                )} AND ([Module] IS NULL OR NOT ({Exact("[Module]", "Identity")})))
                )
                    THROW 51002, 'Occupied destination or invalid source in entitlements.features', 1;

                IF EXISTS (
                    SELECT 1 FROM [entitlements].[QuotaCounters]
                    WHERE {Reserved("[ResourceType]", source, target)}
                )
                    THROW 51002, 'Occupied destination or invalid source in entitlements.quota_counters', 1;

                IF EXISTS (
                    SELECT 1 FROM [entitlements].[quota_reservation_leases]
                    WHERE {Reserved("[ResourceType]", source, target)}
                )
                    THROW 51002, 'Occupied destination or invalid source in entitlements.quota_reservation_leases', 1;

                IF EXISTS (
                    SELECT [TenantId]
                    FROM (
                        SELECT [TenantId], [ResourceType], 1 AS is_counter FROM [entitlements].[QuotaCounters]
                        UNION ALL
                        SELECT [TenantId], [ResourceType], 0 FROM [entitlements].[quota_reservation_leases]
                    ) AS ownership
                    WHERE [ResourceType] COLLATE Latin1_General_100_BIN2 IN (N'{source}', N'{target}')
                    GROUP BY [TenantId]
                    HAVING [TenantId] IS NULL OR COUNT(DISTINCT [ResourceType]) > 1 OR SUM(is_counter) > 1
                )
                    THROW 51003, 'Ambiguous quota counter or lease ownership', 1;

                UPDATE [entitlements].[Features] SET [Name] = '{newFeature}.Enabled' WHERE {Exact(
                    "[Name]",
                    oldFeature + ".Enabled"
                )};
                UPDATE [entitlements].[Features] SET [Name] = '{newFeature}.MaxPerTenant' WHERE {Exact(
                    "[Name]",
                    oldFeature + ".MaxPerTenant"
                )};
                UPDATE [entitlements].[Features] SET [Name] = '{newFeature}.Transfer.Enabled' WHERE {Exact(
                    "[Name]",
                    oldFeature + ".Transfer.Enabled"
                )};
                UPDATE [entitlements].[Features] SET [Name] = '{newFeature}.ResetPassword.Enabled' WHERE {Exact(
                    "[Name]",
                    oldFeature + ".ResetPassword.Enabled"
                )};
                UPDATE [entitlements].[QuotaCounters]
                SET [ResourceType] = '{target}'
                WHERE {Exact("[ResourceType]", source)};
                UPDATE [entitlements].[quota_reservation_leases]
                SET [ResourceType] = '{target}'
                WHERE {Exact("[ResourceType]", source)};
                """
            );
        }
    }
}
