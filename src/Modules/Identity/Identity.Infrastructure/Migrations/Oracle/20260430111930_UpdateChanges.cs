using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class UpdateChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "INCLUDECHILDREN",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "PLATFORMEVENTSONLY",
                table: "WebhookSubscriptions");

            migrationBuilder.AddColumn<int>(
                name: "SCOPE",
                table: "WebhookSubscriptions",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SCOPE",
                table: "WebhookSubscriptions");

            migrationBuilder.AddColumn<bool>(
                name: "INCLUDECHILDREN",
                table: "WebhookSubscriptions",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "PLATFORMEVENTSONLY",
                table: "WebhookSubscriptions",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);
        }
    }
}
