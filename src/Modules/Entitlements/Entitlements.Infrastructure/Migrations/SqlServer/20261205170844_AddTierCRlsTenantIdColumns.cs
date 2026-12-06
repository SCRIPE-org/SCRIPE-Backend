using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "entitlements",
                table: "InvoiceLineItems",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            // Idempotent Tier C RLS backfill from parent Invoices prior to index creation.
            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [entitlements].[InvoiceLineItems] c
                INNER JOIN [entitlements].[Invoices] p ON c.[InvoiceId] = p.[Id]
                WHERE c.[TenantId] = '00000000-0000-0000-0000-000000000000';
                """
            );

            // Fail-closed guard: abort migration if any orphaned Guid.Empty TenantId rows remain,
            // then drop the temporary Guid.Empty column default so future inserts must supply TenantId.
            migrationBuilder.Sql(
                """
                IF EXISTS (
                    SELECT 1
                    FROM [entitlements].[InvoiceLineItems]
                    WHERE [TenantId] = '00000000-0000-0000-0000-000000000000'
                )
                    THROW 50001, 'Tier C RLS backfill left orphaned Guid.Empty TenantId rows in [entitlements].[InvoiceLineItems].', 1;

                DECLARE @df sysname;
                SELECT @df = dc.name
                FROM sys.default_constraints dc
                INNER JOIN sys.columns col ON col.object_id = dc.parent_object_id AND col.column_id = dc.parent_column_id
                INNER JOIN sys.tables t ON t.object_id = dc.parent_object_id
                INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
                WHERE s.name = N'entitlements' AND t.name = N'InvoiceLineItems' AND col.name = N'TenantId';
                IF @df IS NOT NULL
                BEGIN
                    DECLARE @dropSql nvarchar(max) =
                        N'ALTER TABLE [entitlements].[InvoiceLineItems] DROP CONSTRAINT ' + QUOTENAME(@df) + N';';
                    EXEC sp_executesql @dropSql;
                END
                """
            );

            migrationBuilder.CreateIndex(
                name: "IX_inv_line_items_tenant_id",
                schema: "entitlements",
                table: "InvoiceLineItems",
                column: "TenantId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_inv_line_items_tenant_id",
                schema: "entitlements",
                table: "InvoiceLineItems"
            );

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "entitlements",
                table: "InvoiceLineItems"
            );
        }
    }
}
