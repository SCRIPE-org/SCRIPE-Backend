using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "entitlements",
                table: "invoice_line_items",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Idempotent Tier C RLS backfill from parent invoices prior to index creation.
            migrationBuilder.Sql(
                """
                UPDATE entitlements.invoice_line_items c
                SET tenant_id = p.tenant_id
                FROM entitlements.invoices p
                WHERE c.invoice_id = p.id
                  AND c.tenant_id = '00000000-0000-0000-0000-000000000000'::uuid;
                """
            );

            // Fail-closed guard: abort migration if any orphaned Guid.Empty tenant_id rows remain,
            // then drop the temporary Guid.Empty column default so future inserts must supply tenant_id.
            migrationBuilder.Sql(
                """
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1
                        FROM entitlements.invoice_line_items
                        WHERE tenant_id = '00000000-0000-0000-0000-000000000000'::uuid
                    ) THEN
                        RAISE EXCEPTION 'Tier C RLS backfill left orphaned Guid.Empty tenant_id rows in entitlements.invoice_line_items.';
                    END IF;
                END
                $$;

                ALTER TABLE entitlements.invoice_line_items ALTER COLUMN tenant_id DROP DEFAULT;
                """
            );

            migrationBuilder.CreateIndex(
                name: "IX_inv_line_items_tenant_id",
                schema: "entitlements",
                table: "invoice_line_items",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_inv_line_items_tenant_id",
                schema: "entitlements",
                table: "invoice_line_items");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "entitlements",
                table: "invoice_line_items");
        }
    }
}
