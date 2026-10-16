using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.PostgreSql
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
                name: "owner_entity_id",
                table: "media_files",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "owner_entity_type_key",
                table: "media_files",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_media_files_owner_entity_type_key_owner_entity_id",
                table: "media_files",
                columns: new[] { "owner_entity_type_key", "owner_entity_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_media_files_owner_entity_type_key_owner_entity_id",
                table: "media_files");

            migrationBuilder.DropColumn(
                name: "owner_entity_id",
                table: "media_files");

            migrationBuilder.DropColumn(
                name: "owner_entity_type_key",
                table: "media_files");
        }
    }
}
