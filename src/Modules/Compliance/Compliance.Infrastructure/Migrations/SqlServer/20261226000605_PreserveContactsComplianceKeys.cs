using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PreserveContactsComplianceKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "PartyKernel", "Contacts", reverse: false);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "Contacts", "PartyKernel", reverse: true);

        private static string Exact(string column, string valueExpr) =>
            $"({column} COLLATE Latin1_General_100_BIN2 = {valueExpr} AND DATALENGTH(CONVERT(nvarchar(max), {column})) = DATALENGTH({valueExpr}))";

        private static void Move(
            MigrationBuilder migrationBuilder,
            string sourceModule,
            string targetModule,
            bool reverse
        )
        {
            if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            {
                throw new System.NotSupportedException("This migration requires SqlServer.");
            }

            var valuesSql = reverse
                ? """
                  (N'Contact', N'Party'),
                  (N'PersonProfile', N'PartyPerson'),
                  (N'OrganizationProfile', N'PartyOrganization'),
                  (N'ContactRole', N'PartyRole'),
                  (N'ContactRelationship', N'PartyRelationship'),
                  (N'ContactMergeCandidate', N'MergeCandidate'),
                  (N'ContactTenantUsage', N'PartyTenantUsage'),
                  (N'ContactPoint', N'ContactPoint')
                  """
                : """
                  (N'Party', N'Contact'),
                  (N'PartyPerson', N'PersonProfile'),
                  (N'PartyOrganization', N'OrganizationProfile'),
                  (N'PartyRole', N'ContactRole'),
                  (N'PartyRelationship', N'ContactRelationship'),
                  (N'MergeCandidate', N'ContactMergeCandidate'),
                  (N'PartyTenantUsage', N'ContactTenantUsage'),
                  (N'ContactPoint', N'ContactPoint')
                  """;

            migrationBuilder.Sql(
                $"""
                IF @@TRANCOUNT = 0 OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                    THROW 51000, 'Compliance key migration requires a transaction and metadata visibility', 1;
                DECLARE @whitespace nvarchar(6) = N' ' + NCHAR(9) + NCHAR(10) + NCHAR(11) + NCHAR(12) + NCHAR(13);
                DECLARE @rows bigint;
                SELECT @rows = COUNT_BIG(*) FROM [compliance].[DataInventoryItems] WITH (TABLOCKX, HOLDLOCK);
                SELECT @rows = COUNT_BIG(*) FROM [compliance].[DsrModuleExecutions] WITH (TABLOCKX, HOLDLOCK);
                IF EXISTS (
                    SELECT 1 FROM sys.security_predicates AS p
                    JOIN sys.security_policies AS s ON p.object_id = s.object_id
                    WHERE (s.is_enabled = 1 OR s.is_schema_bound = 1)
                      AND p.target_object_id IN (
                          OBJECT_ID(N'[compliance].[DataInventoryItems]'),
                          OBJECT_ID(N'[compliance].[DsrModuleExecutions]')
                      )
                )
                    THROW 51001, 'Compliance key migration requires full row visibility', 1;

                DECLARE @entities TABLE (
                    src nvarchar(200) COLLATE Latin1_General_100_BIN2 PRIMARY KEY,
                    dst nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL
                );
                INSERT INTO @entities (src, dst) VALUES
                {valuesSql};

                IF EXISTS (
                    SELECT 1 FROM [compliance].[DataInventoryItems] t
                    WHERE LOWER(TRIM(@whitespace FROM t.[ModuleName] COLLATE Latin1_General_100_BIN2)) = LOWER(N'{targetModule}' COLLATE Latin1_General_100_BIN2)
                       OR (LOWER(TRIM(@whitespace FROM t.[ModuleName] COLLATE Latin1_General_100_BIN2)) = LOWER(N'{sourceModule}' COLLATE Latin1_General_100_BIN2)
                           AND (NOT {Exact("t.[ModuleName]", $"N'{sourceModule}'")}
                                OR NOT EXISTS (SELECT 1 FROM @entities e WHERE {Exact("t.[EntityName]", "e.src")})))
                )
                    THROW 51002, 'Occupied destination or unmapped entity in compliance.DataInventoryItems', 1;

                IF EXISTS (
                    SELECT 1 FROM [compliance].[DataInventoryItems] t
                    WHERE {Exact("t.[ModuleName]", $"N'{sourceModule}'")}
                    GROUP BY t.[TenantId], t.[EntityName], t.[FieldName] HAVING COUNT(*) > 1
                )
                    THROW 51002, 'Duplicate contacts inventory entry within tenant', 1;

                IF EXISTS (
                    SELECT 1 FROM [compliance].[DsrModuleExecutions] t
                    WHERE LOWER(TRIM(@whitespace FROM t.[ModuleName] COLLATE Latin1_General_100_BIN2)) = LOWER(N'{targetModule}' COLLATE Latin1_General_100_BIN2)
                       OR (LOWER(TRIM(@whitespace FROM t.[ModuleName] COLLATE Latin1_General_100_BIN2)) = LOWER(N'{sourceModule}' COLLATE Latin1_General_100_BIN2)
                           AND NOT {Exact("t.[ModuleName]", $"N'{sourceModule}'")})
                )
                    THROW 51002, 'Occupied destination or noncanonical source in compliance.DsrModuleExecutions', 1;

                UPDATE t
                SET [ModuleName] = N'{targetModule}',
                    [EntityName] = e.dst
                FROM [compliance].[DataInventoryItems] t
                INNER JOIN @entities e ON {Exact("t.[EntityName]", "e.src")}
                WHERE {Exact("t.[ModuleName]", $"N'{sourceModule}'")};

                UPDATE [compliance].[DsrModuleExecutions]
                SET [ModuleName] = N'{targetModule}'
                WHERE {Exact("[ModuleName]", $"N'{sourceModule}'")};
                """
            );
        }
    }
}
