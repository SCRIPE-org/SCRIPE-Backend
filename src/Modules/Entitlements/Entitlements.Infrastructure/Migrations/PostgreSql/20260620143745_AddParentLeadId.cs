using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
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
                name: "parent_lead_id",
                table: "PlatformLeads",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_parent_lead_id",
                table: "PlatformLeads",
                column: "parent_lead_id");

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformLeads_PlatformLeads_parent_lead_id",
                table: "PlatformLeads",
                column: "parent_lead_id",
                principalTable: "PlatformLeads",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PlatformLeads_PlatformLeads_parent_lead_id",
                table: "PlatformLeads");

            migrationBuilder.DropIndex(
                name: "IX_PlatformLeads_parent_lead_id",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "parent_lead_id",
                table: "PlatformLeads");
        }
    }
}
