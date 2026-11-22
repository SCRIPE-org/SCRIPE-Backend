using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchedulableResourcePhotoFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "image_url",
                schema: "venue",
                table: "schedulable_resources",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "photo_metadata",
                schema: "venue",
                table: "schedulable_resources",
                type: "text",
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "image_url",
                schema: "venue",
                table: "schedulable_resources"
            );

            migrationBuilder.DropColumn(
                name: "photo_metadata",
                schema: "venue",
                table: "schedulable_resources"
            );
        }
    }
}
