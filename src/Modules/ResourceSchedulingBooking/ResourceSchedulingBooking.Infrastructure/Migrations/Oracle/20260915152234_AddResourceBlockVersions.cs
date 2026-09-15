using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddResourceBlockVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "VERSION",
                table: "MAINTENANCE_BLOCKS",
                type: "NUMBER(19)",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<long>(
                name: "VERSION",
                table: "BLACKOUTS",
                type: "NUMBER(19)",
                nullable: false,
                defaultValue: 1L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VERSION",
                table: "MAINTENANCE_BLOCKS");

            migrationBuilder.DropColumn(
                name: "VERSION",
                table: "BLACKOUTS");
        }
    }
}
