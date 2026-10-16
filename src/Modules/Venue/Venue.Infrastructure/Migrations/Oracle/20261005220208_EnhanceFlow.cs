using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the EnhanceFlow type.
    /// </summary>
    public partial class EnhanceFlow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SlotPolicy_AllowMultiSlot",
                table: "SCHEDULABLE_RESOURCES",
                type: "NUMBER(1)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SlotPolicy_SlotDurationMinutes",
                table: "SCHEDULABLE_RESOURCES",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SlotPolicy_StartIncrementMinutes",
                table: "SCHEDULABLE_RESOURCES",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SlotPolicy_TimeZoneId",
                table: "SCHEDULABLE_RESOURCES",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SlotPolicy_AllowMultiSlot",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_SlotDurationMinutes",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_StartIncrementMinutes",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_TimeZoneId",
                table: "SCHEDULABLE_RESOURCES");
        }
    }
}
