using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "COMPLIANCE",
                table: "DSR_STATUS_HISTORIES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "COMPLIANCE",
                table: "DSR_MODULE_EXECUTIONS",
                type: "RAW(16)",
                nullable: true);

            // Idempotent Tier C RLS backfill from parent DATA_SUBJECT_REQUESTS prior to index creation.
            migrationBuilder.Sql(
                """
                UPDATE "COMPLIANCE"."DSR_STATUS_HISTORIES" c
                SET c."TENANT_ID" = (
                    SELECT p."TENANT_ID"
                    FROM "COMPLIANCE"."DATA_SUBJECT_REQUESTS" p
                    WHERE p."ID" = c."DATA_SUBJECT_REQUEST_ID"
                )
                WHERE c."TENANT_ID" IS NULL
                  AND EXISTS (
                      SELECT 1
                      FROM "COMPLIANCE"."DATA_SUBJECT_REQUESTS" p
                      WHERE p."ID" = c."DATA_SUBJECT_REQUEST_ID"
                        AND p."TENANT_ID" IS NOT NULL
                  )
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE "COMPLIANCE"."DSR_MODULE_EXECUTIONS" c
                SET c."TENANT_ID" = (
                    SELECT p."TENANT_ID"
                    FROM "COMPLIANCE"."DATA_SUBJECT_REQUESTS" p
                    WHERE p."ID" = c."DATA_SUBJECT_REQUEST_ID"
                )
                WHERE c."TENANT_ID" IS NULL
                  AND EXISTS (
                      SELECT 1
                      FROM "COMPLIANCE"."DATA_SUBJECT_REQUESTS" p
                      WHERE p."ID" = c."DATA_SUBJECT_REQUEST_ID"
                        AND p."TENANT_ID" IS NOT NULL
                  )
                """
            );

            migrationBuilder.CreateIndex(
                name: "IX_dsr_status_hist_tenant_id",
                schema: "COMPLIANCE",
                table: "DSR_STATUS_HISTORIES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_dsr_mod_exec_tenant_id",
                schema: "COMPLIANCE",
                table: "DSR_MODULE_EXECUTIONS",
                column: "TENANT_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_dsr_status_hist_tenant_id",
                schema: "COMPLIANCE",
                table: "DSR_STATUS_HISTORIES");

            migrationBuilder.DropIndex(
                name: "IX_dsr_mod_exec_tenant_id",
                schema: "COMPLIANCE",
                table: "DSR_MODULE_EXECUTIONS");

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "COMPLIANCE",
                table: "DSR_STATUS_HISTORIES");

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "COMPLIANCE",
                table: "DSR_MODULE_EXECUTIONS");
        }
    }
}
