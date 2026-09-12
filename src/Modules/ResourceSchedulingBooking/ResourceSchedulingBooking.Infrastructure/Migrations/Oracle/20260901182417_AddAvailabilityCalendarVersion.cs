using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAvailabilityCalendarVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "VERSION",
                table: "AVAILABILITY_CALENDARS",
                type: "NUMBER(19)",
                nullable: false,
                defaultValue: 1L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VERSION",
                table: "AVAILABILITY_CALENDARS");
        }
    }
}
