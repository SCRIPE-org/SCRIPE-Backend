using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "compliance",
                table: "DsrStatusHistories",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "compliance",
                table: "DsrModuleExecutions",
                type: "uniqueidentifier",
                nullable: true);

            // Idempotent Tier C RLS backfill from parent DataSubjectRequests prior to index creation.
            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [compliance].[DsrStatusHistories] c
                INNER JOIN [compliance].[DataSubjectRequests] p ON c.[DataSubjectRequestId] = p.[Id]
                WHERE c.[TenantId] IS NULL AND p.[TenantId] IS NOT NULL;
                """
            );

            migrationBuilder.Sql(
                """
                UPDATE c
                SET c.[TenantId] = p.[TenantId]
                FROM [compliance].[DsrModuleExecutions] c
                INNER JOIN [compliance].[DataSubjectRequests] p ON c.[DataSubjectRequestId] = p.[Id]
                WHERE c.[TenantId] IS NULL AND p.[TenantId] IS NOT NULL;
                """
            );

            migrationBuilder.CreateIndex(
                name: "IX_dsr_status_hist_tenant_id",
                schema: "compliance",
                table: "DsrStatusHistories",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_dsr_mod_exec_tenant_id",
                schema: "compliance",
                table: "DsrModuleExecutions",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_dsr_status_hist_tenant_id",
                schema: "compliance",
                table: "DsrStatusHistories");

            migrationBuilder.DropIndex(
                name: "IX_dsr_mod_exec_tenant_id",
                schema: "compliance",
                table: "DsrModuleExecutions");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "compliance",
                table: "DsrStatusHistories");

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "compliance",
                table: "DsrModuleExecutions");
        }
    }
}
