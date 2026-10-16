using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.SqlServer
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
                name: "OwnerEntityId",
                table: "MediaFiles",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OwnerEntityTypeKey",
                table: "MediaFiles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MediaFiles_OwnerEntityTypeKey_OwnerEntityId",
                table: "MediaFiles",
                columns: new[] { "OwnerEntityTypeKey", "OwnerEntityId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MediaFiles_OwnerEntityTypeKey_OwnerEntityId",
                table: "MediaFiles");

            migrationBuilder.DropColumn(
                name: "OwnerEntityId",
                table: "MediaFiles");

            migrationBuilder.DropColumn(
                name: "OwnerEntityTypeKey",
                table: "MediaFiles");
        }
    }
}
