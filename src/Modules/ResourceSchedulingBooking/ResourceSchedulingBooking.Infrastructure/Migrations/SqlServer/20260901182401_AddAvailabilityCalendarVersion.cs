using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddAvailabilityCalendarVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "AvailabilityCalendars",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Version",
                table: "AvailabilityCalendars");
        }
    }
}
