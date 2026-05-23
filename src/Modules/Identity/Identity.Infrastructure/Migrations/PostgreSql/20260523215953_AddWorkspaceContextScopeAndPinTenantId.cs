using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddWorkspaceContextScopeAndPinTenantId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_admin_workspace_pins_admin_id",
                table: "admin_workspace_pins");

            migrationBuilder.DropIndex(
                name: "IX_admin_workspace_pins_admin_id_workspace_id",
                table: "admin_workspace_pins");

            migrationBuilder.AddColumn<string>(
                name: "context_scope",
                table: "workspaces",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Both");

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "admin_workspace_pins",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_admin_workspace_pins_admin_id_tenant_id",
                table: "admin_workspace_pins",
                columns: new[] { "admin_id", "tenant_id" });

            migrationBuilder.CreateIndex(
                name: "IX_admin_workspace_pins_admin_id_tenant_id_workspace_id",
                table: "admin_workspace_pins",
                columns: new[] { "admin_id", "tenant_id", "workspace_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_admin_workspace_pins_admin_id_tenant_id",
                table: "admin_workspace_pins");

            migrationBuilder.DropIndex(
                name: "IX_admin_workspace_pins_admin_id_tenant_id_workspace_id",
                table: "admin_workspace_pins");

            migrationBuilder.DropColumn(
                name: "context_scope",
                table: "workspaces");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "admin_workspace_pins");

            migrationBuilder.CreateIndex(
                name: "IX_admin_workspace_pins_admin_id",
                table: "admin_workspace_pins",
                column: "admin_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_workspace_pins_admin_id_workspace_id",
                table: "admin_workspace_pins",
                columns: new[] { "admin_id", "workspace_id" },
                unique: true);
        }
    }
}
