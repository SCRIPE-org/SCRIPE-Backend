using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountComplianceKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "User", "CustomerAccount");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "CustomerAccount", "User");

        private static void Move(MigrationBuilder migrationBuilder, string source, string target)
        {
            if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
                throw new System.NotSupportedException("This migration requires SqlServer.");

            // Lock every affected table and validate all rows before changing any reference.
            migrationBuilder.Sql(
                $"""
                IF @@TRANCOUNT = 0 OR ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                    THROW 51000, 'Require a transaction and metadata visibility', 1;
                DECLARE @whitespace nvarchar(6) = N' ' + NCHAR(9) + NCHAR(10) + NCHAR(11) + NCHAR(12) + NCHAR(13);
                DECLARE @rows bigint;
                SELECT @rows = COUNT_BIG(*) FROM [compliance].[DataInventoryItems] WITH (TABLOCKX, HOLDLOCK);
                IF EXISTS (
                    SELECT 1 FROM sys.security_predicates AS p
                    JOIN sys.security_policies AS s ON p.object_id = s.object_id
                    WHERE s.is_enabled = 1 AND OBJECT_SCHEMA_NAME(p.target_object_id) = N'compliance'
                      AND OBJECT_NAME(p.target_object_id) IN ('DataInventoryItems')
                )
                    THROW 51001, 'Require full row visibility', 1;
                IF EXISTS (
                    SELECT 1 FROM [compliance].[DataInventoryItems]
                    WHERE LOWER(TRIM(@whitespace FROM [ModuleName] COLLATE Latin1_General_100_BIN2)) = 'identity'
                      AND LOWER(TRIM(@whitespace FROM [EntityName] COLLATE Latin1_General_100_BIN2)) IN (LOWER('{source}'), LOWER('{target}'))
                      AND LOWER(TRIM(@whitespace FROM [FieldName] COLLATE Latin1_General_100_BIN2)) IN ('email', 'fullname', 'passwordhash', 'phonenumber')
                      AND NOT (([ModuleName] COLLATE Latin1_General_100_BIN2 = N'Identity' AND DATALENGTH(CONVERT(nvarchar(max), [ModuleName])) = DATALENGTH(N'Identity'))
                      AND ([EntityName] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [EntityName])) = DATALENGTH(N'{source}'))
                      AND (([FieldName] COLLATE Latin1_General_100_BIN2 = N'Email' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'Email'))
                           OR ([FieldName] COLLATE Latin1_General_100_BIN2 = N'FullName' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'FullName'))
                           OR ([FieldName] COLLATE Latin1_General_100_BIN2 = N'PasswordHash' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'PasswordHash'))
                           OR ([FieldName] COLLATE Latin1_General_100_BIN2 = N'PhoneNumber' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'PhoneNumber'))))
                )
                    THROW 51002, 'Occupied or noncanonical customer inventory key', 1;
                IF EXISTS (
                    SELECT 1 FROM [compliance].[DataInventoryItems]
                    WHERE ([ModuleName] COLLATE Latin1_General_100_BIN2 = N'Identity' AND DATALENGTH(CONVERT(nvarchar(max), [ModuleName])) = DATALENGTH(N'Identity'))
                      AND ([EntityName] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [EntityName])) = DATALENGTH(N'{source}'))
                      AND (([FieldName] COLLATE Latin1_General_100_BIN2 = N'Email' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'Email'))
                           OR ([FieldName] COLLATE Latin1_General_100_BIN2 = N'FullName' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'FullName'))
                           OR ([FieldName] COLLATE Latin1_General_100_BIN2 = N'PasswordHash' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'PasswordHash'))
                           OR ([FieldName] COLLATE Latin1_General_100_BIN2 = N'PhoneNumber' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'PhoneNumber')))
                    GROUP BY [TenantId], [FieldName] HAVING COUNT(*) > 1
                )
                    THROW 51002, 'Duplicate customer inventory field within tenant', 1;
                UPDATE [compliance].[DataInventoryItems] SET [EntityName] = N'{target}'
                WHERE ([ModuleName] COLLATE Latin1_General_100_BIN2 = N'Identity' AND DATALENGTH(CONVERT(nvarchar(max), [ModuleName])) = DATALENGTH(N'Identity'))
                  AND ([EntityName] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [EntityName])) = DATALENGTH(N'{source}'))
                  AND (([FieldName] COLLATE Latin1_General_100_BIN2 = N'Email' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'Email'))
                       OR ([FieldName] COLLATE Latin1_General_100_BIN2 = N'FullName' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'FullName'))
                       OR ([FieldName] COLLATE Latin1_General_100_BIN2 = N'PasswordHash' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'PasswordHash'))
                       OR ([FieldName] COLLATE Latin1_General_100_BIN2 = N'PhoneNumber' AND DATALENGTH(CONVERT(nvarchar(max), [FieldName])) = DATALENGTH(N'PhoneNumber')));
                """
            );
        }
    }
}
