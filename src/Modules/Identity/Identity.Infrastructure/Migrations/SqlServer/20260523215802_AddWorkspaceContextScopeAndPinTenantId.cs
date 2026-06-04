using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddWorkspaceContextScopeAndPinTenantId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AdminWorkspacePins_AdminId",
                table: "AdminWorkspacePins");

            migrationBuilder.DropIndex(
                name: "IX_AdminWorkspacePins_AdminId_WorkspaceId",
                table: "AdminWorkspacePins");

            migrationBuilder.AddColumn<string>(
                name: "ContextScope",
                table: "Workspaces",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Both");

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "AdminWorkspacePins",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdminWorkspacePins_AdminId_TenantId",
                table: "AdminWorkspacePins",
                columns: new[] { "AdminId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminWorkspacePins_AdminId_TenantId_WorkspaceId",
                table: "AdminWorkspacePins",
                columns: new[] { "AdminId", "TenantId", "WorkspaceId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AdminWorkspacePins_AdminId_TenantId",
                table: "AdminWorkspacePins");

            migrationBuilder.DropIndex(
                name: "IX_AdminWorkspacePins_AdminId_TenantId_WorkspaceId",
                table: "AdminWorkspacePins");

            migrationBuilder.DropColumn(
                name: "ContextScope",
                table: "Workspaces");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "AdminWorkspacePins");

            migrationBuilder.CreateIndex(
                name: "IX_AdminWorkspacePins_AdminId",
                table: "AdminWorkspacePins",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_AdminWorkspacePins_AdminId_WorkspaceId",
                table: "AdminWorkspacePins",
                columns: new[] { "AdminId", "WorkspaceId" },
                unique: true);
        }
    }
}
