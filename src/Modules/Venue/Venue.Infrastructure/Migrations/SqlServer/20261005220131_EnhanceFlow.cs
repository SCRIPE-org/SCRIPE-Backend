using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.SqlServer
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
                table: "SchedulableResources",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SlotPolicy_SlotDurationMinutes",
                table: "SchedulableResources",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SlotPolicy_StartIncrementMinutes",
                table: "SchedulableResources",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SlotPolicy_TimeZoneId",
                table: "SchedulableResources",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SlotPolicy_AllowMultiSlot",
                table: "SchedulableResources");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_SlotDurationMinutes",
                table: "SchedulableResources");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_StartIncrementMinutes",
                table: "SchedulableResources");

            migrationBuilder.DropColumn(
                name: "SlotPolicy_TimeZoneId",
                table: "SchedulableResources");
        }
    }
}
