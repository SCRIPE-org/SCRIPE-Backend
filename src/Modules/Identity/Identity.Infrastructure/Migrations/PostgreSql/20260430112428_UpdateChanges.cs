using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class UpdateChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "include_children",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "platform_events_only",
                table: "WebhookSubscriptions");

            migrationBuilder.AddColumn<int>(
                name: "scope",
                table: "WebhookSubscriptions",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "scope",
                table: "WebhookSubscriptions");

            migrationBuilder.AddColumn<bool>(
                name: "include_children",
                table: "WebhookSubscriptions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "platform_events_only",
                table: "WebhookSubscriptions",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
