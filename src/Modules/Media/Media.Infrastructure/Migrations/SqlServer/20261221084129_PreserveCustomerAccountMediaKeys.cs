using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountMediaKeys : Migration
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
                SELECT @rows = COUNT_BIG(*) FROM [media].[MediaFiles] WITH (TABLOCKX, HOLDLOCK);
                IF EXISTS (
                    SELECT 1 FROM sys.security_predicates AS p
                    JOIN sys.security_policies AS s ON p.object_id = s.object_id
                    WHERE s.is_enabled = 1 AND OBJECT_SCHEMA_NAME(p.target_object_id) = N'media'
                      AND OBJECT_NAME(p.target_object_id) IN ('MediaFiles')
                )
                    THROW 51001, 'Require full row visibility', 1;
                IF EXISTS (
                    SELECT 1 FROM [media].[MediaFiles]
                    WHERE LOWER(TRIM(@whitespace FROM [OwnerEntityTypeKey] COLLATE Latin1_General_100_BIN2)) = LOWER('{target}')
                       OR (LOWER(TRIM(@whitespace FROM [OwnerEntityTypeKey] COLLATE Latin1_General_100_BIN2)) = LOWER('{source}') AND NOT ([OwnerEntityTypeKey] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [OwnerEntityTypeKey])) = DATALENGTH(N'{source}')))
                       OR (([OwnerEntityTypeKey] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [OwnerEntityTypeKey])) = DATALENGTH(N'{source}')) AND [OwnerEntityId] IS NULL)
                )
                    THROW 51002, 'Occupied destination or invalid customer reference', 1;
                UPDATE [media].[MediaFiles] SET [OwnerEntityTypeKey] = N'{target}'
                WHERE ([OwnerEntityTypeKey] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH(CONVERT(nvarchar(max), [OwnerEntityTypeKey])) = DATALENGTH(N'{source}'));
                """
            );
        }
    }
}
