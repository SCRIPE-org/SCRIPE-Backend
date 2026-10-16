using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddDsrExportDataJson type.
    /// </summary>
    public partial class AddDsrExportDataJson : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EXPORT_DATA_JSON",
                table: "DATA_SUBJECT_REQUESTS",
                type: "CLOB",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EXPORT_DATA_JSON",
                table: "DATA_SUBJECT_REQUESTS");
        }
    }
}
