using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class UpdateChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IncludeChildren",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "PlatformEventsOnly",
                table: "WebhookSubscriptions");

            migrationBuilder.AddColumn<int>(
                name: "Scope",
                table: "WebhookSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Scope",
                table: "WebhookSubscriptions");

            migrationBuilder.AddColumn<bool>(
                name: "IncludeChildren",
                table: "WebhookSubscriptions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "PlatformEventsOnly",
                table: "WebhookSubscriptions",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }
    }
}
