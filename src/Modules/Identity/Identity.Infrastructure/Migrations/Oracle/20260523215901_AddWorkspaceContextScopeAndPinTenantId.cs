using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddWorkspaceContextScopeAndPinTenantId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_WORKSPACEID",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.AddColumn<string>(
                name: "CONTEXTSCOPE",
                table: "WORKSPACES",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Both");

            migrationBuilder.AddColumn<Guid>(
                name: "TENANTID",
                table: "ADMINWORKSPACEPINS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_TENANTID",
                table: "ADMINWORKSPACEPINS",
                columns: new[] { "ADMINID", "TENANTID" });

            migrationBuilder.CreateIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_TENANTID_WORKSPACEID",
                table: "ADMINWORKSPACEPINS",
                columns: new[] { "ADMINID", "TENANTID", "WORKSPACEID" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_TENANTID",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_TENANTID_WORKSPACEID",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.DropColumn(
                name: "CONTEXTSCOPE",
                table: "WORKSPACES");

            migrationBuilder.DropColumn(
                name: "TENANTID",
                table: "ADMINWORKSPACEPINS");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID",
                table: "ADMINWORKSPACEPINS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_WORKSPACEID",
                table: "ADMINWORKSPACEPINS",
                columns: new[] { "ADMINID", "WORKSPACEID" },
                unique: true);
        }
    }
}
