using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "media");

            migrationBuilder.RenameTable(
                name: "medias",
                newName: "medias",
                newSchema: "media");

            migrationBuilder.RenameTable(
                name: "media_folders",
                newName: "media_folders",
                newSchema: "media");

            migrationBuilder.RenameTable(
                name: "media_files",
                newName: "media_files",
                newSchema: "media");

            migrationBuilder.RenameTable(
                name: "media_access_grants",
                newName: "media_access_grants",
                newSchema: "media");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "medias",
                schema: "media",
                newName: "medias");

            migrationBuilder.RenameTable(
                name: "media_folders",
                schema: "media",
                newName: "media_folders");

            migrationBuilder.RenameTable(
                name: "media_files",
                schema: "media",
                newName: "media_files");

            migrationBuilder.RenameTable(
                name: "media_access_grants",
                schema: "media",
                newName: "media_access_grants");
        }
    }
}
