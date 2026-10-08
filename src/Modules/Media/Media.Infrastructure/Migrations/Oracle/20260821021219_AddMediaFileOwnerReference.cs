using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddMediaFileOwnerReference type.
    /// </summary>
    public partial class AddMediaFileOwnerReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OWNER_ENTITY_ID",
                table: "MEDIA_FILES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OWNER_ENTITY_TYPE_KEY",
                table: "MEDIA_FILES",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MEDIA_FILES_OWNER_ENTITY_TYPE_KEY_OWNER_ENTITY_ID",
                table: "MEDIA_FILES",
                columns: new[] { "OWNER_ENTITY_TYPE_KEY", "OWNER_ENTITY_ID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MEDIA_FILES_OWNER_ENTITY_TYPE_KEY_OWNER_ENTITY_ID",
                table: "MEDIA_FILES");

            migrationBuilder.DropColumn(
                name: "OWNER_ENTITY_ID",
                table: "MEDIA_FILES");

            migrationBuilder.DropColumn(
                name: "OWNER_ENTITY_TYPE_KEY",
                table: "MEDIA_FILES");
        }
    }
}
