using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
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
                name: "updated_at",
                table: "PlatformLeads",
                newName: "created_at");

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "PlatformLeads",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "PlatformLeads",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "PlatformLeads",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "OperationalAlerts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "OperationalAlerts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "OperationalAlerts",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "created_by",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "PlatformLeads");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "OperationalAlerts");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "OperationalAlerts");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "OperationalAlerts");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "PlatformLeads",
                newName: "updated_at");
        }
    }
}
