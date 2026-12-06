using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "INVOICE_LINE_ITEMS",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Idempotent Tier C RLS backfill from parent INVOICES prior to index creation.
            migrationBuilder.Sql(
                """
                UPDATE "ENTITLEMENTS"."INVOICE_LINE_ITEMS" c
                SET c."TENANT_ID" = (
                    SELECT p."TENANT_ID"
                    FROM "ENTITLEMENTS"."INVOICES" p
                    WHERE p."ID" = c."INVOICE_ID"
                )
                WHERE c."TENANT_ID" = HEXTORAW('00000000000000000000000000000000')
                  AND EXISTS (
                      SELECT 1
                      FROM "ENTITLEMENTS"."INVOICES" p
                      WHERE p."ID" = c."INVOICE_ID"
                  )
                """
            );

            // Fail-closed guard: abort migration if any orphaned Guid.Empty TENANT_ID rows remain,
            // then drop the temporary Guid.Empty column default so future inserts must supply TENANT_ID.
            migrationBuilder.Sql(
                """
                DECLARE
                    v_orphans NUMBER;
                BEGIN
                    SELECT COUNT(*) INTO v_orphans
                    FROM "ENTITLEMENTS"."INVOICE_LINE_ITEMS"
                    WHERE "TENANT_ID" = HEXTORAW('00000000000000000000000000000000');
                    IF v_orphans > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'Tier C RLS backfill left orphaned Guid.Empty TENANT_ID rows in ENTITLEMENTS.INVOICE_LINE_ITEMS.');
                    END IF;
                END;
                """
            );

            migrationBuilder.Sql(
                """
                ALTER TABLE "ENTITLEMENTS"."INVOICE_LINE_ITEMS" MODIFY ("TENANT_ID" DEFAULT NULL)
                """
            );

            migrationBuilder.CreateIndex(
                name: "IX_inv_line_items_tenant_id",
                schema: "ENTITLEMENTS",
                table: "INVOICE_LINE_ITEMS",
                column: "TENANT_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_inv_line_items_tenant_id",
                schema: "ENTITLEMENTS",
                table: "INVOICE_LINE_ITEMS");

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "INVOICE_LINE_ITEMS");
        }
    }
}
