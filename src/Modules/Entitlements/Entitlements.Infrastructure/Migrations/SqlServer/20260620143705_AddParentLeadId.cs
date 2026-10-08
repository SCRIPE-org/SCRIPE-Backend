using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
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
                name: "ParentLeadId",
                table: "PlatformLeads",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_ParentLeadId",
                table: "PlatformLeads",
                column: "ParentLeadId");

            migrationBuilder.AddForeignKey(
                name: "FK_PlatformLeads_PlatformLeads_ParentLeadId",
                table: "PlatformLeads",
                column: "ParentLeadId",
                principalTable: "PlatformLeads",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PlatformLeads_PlatformLeads_ParentLeadId",
                table: "PlatformLeads");

            migrationBuilder.DropIndex(
                name: "IX_PlatformLeads_ParentLeadId",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "ParentLeadId",
                table: "PlatformLeads");
        }
    }
}
