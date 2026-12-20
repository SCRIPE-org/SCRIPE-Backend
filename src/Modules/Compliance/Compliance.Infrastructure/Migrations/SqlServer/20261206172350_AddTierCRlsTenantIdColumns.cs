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
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                schema: "compliance",
                table: "DsrModuleExecutions",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_dsr_status_hist_tenant_id",
                schema: "compliance",
                table: "DsrStatusHistories",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_dsr_mod_exec_tenant_id",
                schema: "compliance",
                table: "DsrModuleExecutions",
                column: "TenantId"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_dsr_status_hist_tenant_id",
                schema: "compliance",
                table: "DsrStatusHistories"
            );

            migrationBuilder.DropIndex(
                name: "IX_dsr_mod_exec_tenant_id",
                schema: "compliance",
                table: "DsrModuleExecutions"
            );

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "compliance",
                table: "DsrStatusHistories"
            );

            migrationBuilder.DropColumn(
                name: "TenantId",
                schema: "compliance",
                table: "DsrModuleExecutions"
            );
        }
    }
}
