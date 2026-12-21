using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountFinanceKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "identity.user", "identity.customer-account");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "identity.customer-account", "identity.user");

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
                SELECT @rows = COUNT_BIG(*) FROM [finance].[CustomerInvoices] WITH (TABLOCKX, HOLDLOCK);
                SELECT @rows = COUNT_BIG(*) FROM [finance].[CustomerInvoiceLines] WITH (TABLOCKX, HOLDLOCK);
                SELECT @rows = COUNT_BIG(*) FROM [finance].[RecordedPayments] WITH (TABLOCKX, HOLDLOCK);
                IF EXISTS (
                    SELECT 1 FROM sys.security_predicates AS p
                    JOIN sys.security_policies AS s ON p.object_id = s.object_id
                    WHERE s.is_enabled = 1 AND OBJECT_SCHEMA_NAME(p.target_object_id) = N'finance'
                      AND OBJECT_NAME(p.target_object_id) IN ('CustomerInvoices', 'CustomerInvoiceLines', 'RecordedPayments')
                )
                    THROW 51001, 'Require full row visibility', 1;
                IF EXISTS (
                    SELECT 1 FROM [finance].[CustomerInvoices]
                    WHERE LOWER(TRIM(@whitespace FROM [SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2)) = LOWER('{target}')
                       OR (LOWER(TRIM(@whitespace FROM [SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2)) = LOWER('{source}') AND NOT ([SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [SourceEntityTypeKey])) = DATALENGTH(N'{source}')))
                )
                    THROW 51002, 'Occupied destination or invalid customer reference', 1;
                IF EXISTS (
                    SELECT 1 FROM [finance].[CustomerInvoiceLines]
                    WHERE LOWER(TRIM(@whitespace FROM [SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2)) = LOWER('{target}')
                       OR (LOWER(TRIM(@whitespace FROM [SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2)) = LOWER('{source}') AND NOT ([SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [SourceEntityTypeKey])) = DATALENGTH(N'{source}')))
                )
                    THROW 51002, 'Occupied destination or invalid customer reference', 1;
                IF EXISTS (
                    SELECT 1 FROM [finance].[RecordedPayments]
                    WHERE LOWER(TRIM(@whitespace FROM [SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2)) = LOWER('{target}')
                       OR (LOWER(TRIM(@whitespace FROM [SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2)) = LOWER('{source}') AND NOT ([SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [SourceEntityTypeKey])) = DATALENGTH(N'{source}')))
                )
                    THROW 51002, 'Occupied destination or invalid customer reference', 1;
                UPDATE [finance].[CustomerInvoices] SET [SourceEntityTypeKey] = N'{target}'
                WHERE ([SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [SourceEntityTypeKey])) = DATALENGTH(N'{source}'));
                UPDATE [finance].[CustomerInvoiceLines] SET [SourceEntityTypeKey] = N'{target}'
                WHERE ([SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [SourceEntityTypeKey])) = DATALENGTH(N'{source}'));
                UPDATE [finance].[RecordedPayments] SET [SourceEntityTypeKey] = N'{target}'
                WHERE ([SourceEntityTypeKey] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [SourceEntityTypeKey])) = DATALENGTH(N'{source}'));
                """
            );
        }
    }
}
