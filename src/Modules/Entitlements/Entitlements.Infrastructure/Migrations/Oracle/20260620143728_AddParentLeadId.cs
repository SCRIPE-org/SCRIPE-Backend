using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddParentLeadId type.
    /// </summary>
    public partial class AddParentLeadId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PARENTLEADID",
                table: "PlatformLeads",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_PARENTLEADID",
                table: "PlatformLeads",
                column: "PARENTLEADID");

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformLeads_PlatformLeads_PARENTLEADID",
                table: "PlatformLeads",
                column: "PARENTLEADID",
                principalTable: "PlatformLeads",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PlatformLeads_PlatformLeads_PARENTLEADID",
                table: "PlatformLeads");

            migrationBuilder.DropIndex(
                name: "IX_PlatformLeads_PARENTLEADID",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "PARENTLEADID",
                table: "PlatformLeads");
        }
    }
}
