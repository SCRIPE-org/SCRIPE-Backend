using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "compliance",
                table: "dsr_status_histories",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "compliance",
                table: "dsr_module_executions",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_dsr_status_hist_tenant_id",
                schema: "compliance",
                table: "dsr_status_histories",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_dsr_mod_exec_tenant_id",
                schema: "compliance",
                table: "dsr_module_executions",
                column: "tenant_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_dsr_status_hist_tenant_id",
                schema: "compliance",
                table: "dsr_status_histories"
            );

            migrationBuilder.DropIndex(
                name: "IX_dsr_mod_exec_tenant_id",
                schema: "compliance",
                table: "dsr_module_executions"
            );

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "compliance",
                table: "dsr_status_histories"
            );

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "compliance",
                table: "dsr_module_executions"
            );
        }
    }
}
