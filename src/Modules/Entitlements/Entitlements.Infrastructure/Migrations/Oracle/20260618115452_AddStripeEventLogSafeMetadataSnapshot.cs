using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddStripeEventLogSafeMetadataSnapshot type.
    /// </summary>
    public partial class AddStripeEventLogSafeMetadataSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SAFEMETADATAJSON",
                table: "StripeEventLogs",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SAFEMETADATAJSON",
                table: "StripeEventLogs");
        }
    }
}
