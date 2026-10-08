using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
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
                name: "UpdatedAt",
                table: "PlatformLeads",
                newName: "CreatedAt");

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "PlatformLeads",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "PlatformLeads",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "PlatformLeads",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "OperationalAlerts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "OperationalAlerts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "OperationalAlerts",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "OperationalAlerts");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "OperationalAlerts");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "OperationalAlerts");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "PlatformLeads",
                newName: "UpdatedAt");
        }
    }
}
