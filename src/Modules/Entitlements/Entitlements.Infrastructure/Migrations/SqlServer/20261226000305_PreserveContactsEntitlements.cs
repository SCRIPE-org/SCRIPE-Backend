using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PreserveContactsEntitlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "party", "contact", "PartyKernel", "Contacts", "PartyKernel.Parties.MaxPerTenant", "Contacts.Contacts.MaxPerTenant");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "contact", "party", "Contacts", "PartyKernel", "Contacts.Contacts.MaxPerTenant", "PartyKernel.Parties.MaxPerTenant");

        private static string Exact(string column, string key) =>
            $"({column} COLLATE Latin1_General_100_BIN2 = N'{key}' AND DATALENGTH({column}) = DATALENGTH(N'{key}'))";

        private static string Reserved(string column, string source, string target)
        {
            var normalized = $"LOWER(TRIM(@whitespace FROM {column}) COLLATE Latin1_General_100_BIN2)";
            return $"({normalized} = LOWER(N'{target}' COLLATE Latin1_General_100_BIN2) OR "
                + $"({normalized} = LOWER(N'{source}' COLLATE Latin1_General_100_BIN2) AND NOT {Exact(column, source)}))";
        }

        private static void Move(
            MigrationBuilder migrationBuilder,
            string sourceQuota,
            string targetQuota,
            string sourceModule,
            string targetModule,
            string sourceMaxFeature,
            string targetMaxFeature
        )
        {
            if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            {
                throw new System.NotSupportedException("This key migration requires SqlServer.");
            }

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
                       WHERE (policyInfo.is_enabled = 1 OR policyInfo.is_schema_bound = 1) AND predicateInfo.target_object_id IN (
                           OBJECT_ID(N'[entitlements].[Features]'),
                           OBJECT_ID(N'[entitlements].[QuotaCounters]'),
                           OBJECT_ID(N'[entitlements].[quota_reservation_leases]')
                       )
                   )
                    THROW 51001, 'Entitlements key migration requires complete row visibility', 1;

                IF EXISTS (
                    SELECT 1 FROM [entitlements].[Features]
                    WHERE {Reserved("[Name]", sourceModule + ".Access", targetModule + ".Access")}
                       OR ({Exact("[Name]", sourceModule + ".Access")} AND ([Module] IS NULL OR NOT {Exact("[Module]", sourceModule)}))
                       OR {Reserved("[Name]", sourceModule + ".Enabled", targetModule + ".Enabled")}
                       OR ({Exact("[Name]", sourceModule + ".Enabled")} AND ([Module] IS NULL OR NOT {Exact("[Module]", sourceModule)}))
                       OR {Reserved("[Name]", sourceMaxFeature, targetMaxFeature)}
                       OR ({Exact("[Name]", sourceMaxFeature)} AND ([Module] IS NULL OR NOT {Exact("[Module]", sourceModule)}))
                       OR {Reserved("[Name]", sourceModule + ".DataImport", targetModule + ".DataImport")}
                       OR ({Exact("[Name]", sourceModule + ".DataImport")} AND ([Module] IS NULL OR NOT {Exact("[Module]", sourceModule)}))
                )
                    THROW 51002, 'Occupied destination or invalid source in entitlements.Features', 1;

                IF EXISTS (
                    SELECT 1 FROM [entitlements].[QuotaCounters]
                    WHERE {Reserved("[ResourceType]", sourceQuota, targetQuota)}
                )
                    THROW 51002, 'Occupied destination or invalid source in entitlements.QuotaCounters', 1;

                IF EXISTS (
                    SELECT 1 FROM [entitlements].[quota_reservation_leases]
                    WHERE {Reserved("[ResourceType]", sourceQuota, targetQuota)}
                )
                    THROW 51002, 'Occupied destination or invalid source in entitlements.quota_reservation_leases', 1;

                IF EXISTS (
                    SELECT [TenantId]
                    FROM (
                        SELECT [TenantId], [ResourceType], 1 AS is_counter FROM [entitlements].[QuotaCounters]
                        UNION ALL
                        SELECT [TenantId], [ResourceType], 0 FROM [entitlements].[quota_reservation_leases]
                    ) AS ownership
                    WHERE [ResourceType] COLLATE Latin1_General_100_BIN2 IN (N'{sourceQuota}', N'{targetQuota}')
                    GROUP BY [TenantId]
                    HAVING [TenantId] IS NULL OR COUNT(DISTINCT [ResourceType]) > 1 OR SUM(is_counter) > 1
                )
                    THROW 51003, 'Ambiguous quota counter or lease ownership for Contacts', 1;

                UPDATE [entitlements].[Features] SET [Name] = N'{targetModule}.Access', [Module] = N'{targetModule}' WHERE {Exact("[Name]", sourceModule + ".Access")};
                UPDATE [entitlements].[Features] SET [Name] = N'{targetModule}.Enabled', [Module] = N'{targetModule}' WHERE {Exact("[Name]", sourceModule + ".Enabled")};
                UPDATE [entitlements].[Features] SET [Name] = N'{targetMaxFeature}', [Module] = N'{targetModule}' WHERE {Exact("[Name]", sourceMaxFeature)};
                UPDATE [entitlements].[Features] SET [Name] = N'{targetModule}.DataImport', [Module] = N'{targetModule}' WHERE {Exact("[Name]", sourceModule + ".DataImport")};
                UPDATE [entitlements].[QuotaCounters] SET [ResourceType] = N'{targetQuota}' WHERE {Exact("[ResourceType]", sourceQuota)};
                UPDATE [entitlements].[quota_reservation_leases] SET [ResourceType] = N'{targetQuota}' WHERE {Exact("[ResourceType]", sourceQuota)};
                """
            );
        }
    }
}
