using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the UpdateOperationalAlertAndPlatformLeadInheritance type.
    /// </summary>
    public partial class UpdateOperationalAlertAndPlatformLeadInheritance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "UPDATEDAT",
                table: "PlatformLeads",
                newName: "CREATEDAT");

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "PlatformLeads",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "PlatformLeads",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "PlatformLeads",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "OperationalAlerts",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "OperationalAlerts",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "OperationalAlerts",
                type: "RAW(16)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "OperationalAlerts");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "OperationalAlerts");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "OperationalAlerts");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PlatformLeads",
                newName: "UPDATEDAT");
        }
    }
}
