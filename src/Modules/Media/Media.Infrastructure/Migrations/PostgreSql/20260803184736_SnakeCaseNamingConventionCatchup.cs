using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MediaAccessGrants_MediaFiles_media_file_id",
                table: "MediaAccessGrants");

            migrationBuilder.DropForeignKey(
                name: "FK_MediaFiles_MediaFolders_folder_id",
                table: "MediaFiles");

            migrationBuilder.DropForeignKey(
                name: "FK_MediaFolders_MediaFolders_parent_folder_id",
                table: "MediaFolders");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Medias",
                table: "Medias");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MediaFolders",
                table: "MediaFolders");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MediaFiles",
                table: "MediaFiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MediaAccessGrants",
                table: "MediaAccessGrants");

            migrationBuilder.RenameTable(
                name: "Medias",
                newName: "medias");

            migrationBuilder.RenameTable(
                name: "MediaFolders",
                newName: "media_folders");

            migrationBuilder.RenameTable(
                name: "MediaFiles",
                newName: "media_files");

            migrationBuilder.RenameTable(
                name: "MediaAccessGrants",
                newName: "media_access_grants");

            migrationBuilder.RenameIndex(
                name: "IX_MediaFolders_tenant_id",
                table: "media_folders",
                newName: "IX_media_folders_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_MediaFolders_parent_folder_id",
                table: "media_folders",
                newName: "IX_media_folders_parent_folder_id");

            migrationBuilder.RenameIndex(
                name: "IX_MediaFiles_tenant_id",
                table: "media_files",
                newName: "IX_media_files_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_MediaFiles_folder_id",
                table: "media_files",
                newName: "IX_media_files_folder_id");

            migrationBuilder.RenameIndex(
                name: "IX_MediaAccessGrants_tenant_id",
                table: "media_access_grants",
                newName: "IX_media_access_grants_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_MediaAccessGrants_media_file_id",
                table: "media_access_grants",
                newName: "IX_media_access_grants_media_file_id");

            migrationBuilder.RenameIndex(
                name: "IX_MediaAccessGrants_granted_to_user_id_media_file_id",
                table: "media_access_grants",
                newName: "IX_media_access_grants_granted_to_user_id_media_file_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_medias",
                table: "medias",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_media_folders",
                table: "media_folders",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_media_files",
                table: "media_files",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_media_access_grants",
                table: "media_access_grants",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_media_access_grants_media_files_media_file_id",
                table: "media_access_grants",
                column: "media_file_id",
                principalTable: "media_files",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_media_files_media_folders_folder_id",
                table: "media_files",
                column: "folder_id",
                principalTable: "media_folders",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_media_folders_media_folders_parent_folder_id",
                table: "media_folders",
                column: "parent_folder_id",
                principalTable: "media_folders",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_media_access_grants_media_files_media_file_id",
                table: "media_access_grants");

            migrationBuilder.DropForeignKey(
                name: "FK_media_files_media_folders_folder_id",
                table: "media_files");

            migrationBuilder.DropForeignKey(
                name: "FK_media_folders_media_folders_parent_folder_id",
                table: "media_folders");

            migrationBuilder.DropPrimaryKey(
                name: "PK_medias",
                table: "medias");

            migrationBuilder.DropPrimaryKey(
                name: "PK_media_folders",
                table: "media_folders");

            migrationBuilder.DropPrimaryKey(
                name: "PK_media_files",
                table: "media_files");

            migrationBuilder.DropPrimaryKey(
                name: "PK_media_access_grants",
                table: "media_access_grants");

            migrationBuilder.RenameTable(
                name: "medias",
                newName: "Medias");

            migrationBuilder.RenameTable(
                name: "media_folders",
                newName: "MediaFolders");

            migrationBuilder.RenameTable(
                name: "media_files",
                newName: "MediaFiles");

            migrationBuilder.RenameTable(
                name: "media_access_grants",
                newName: "MediaAccessGrants");

            migrationBuilder.RenameIndex(
                name: "IX_media_folders_tenant_id",
                table: "MediaFolders",
                newName: "IX_MediaFolders_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_media_folders_parent_folder_id",
                table: "MediaFolders",
                newName: "IX_MediaFolders_parent_folder_id");

            migrationBuilder.RenameIndex(
                name: "IX_media_files_tenant_id",
                table: "MediaFiles",
                newName: "IX_MediaFiles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_media_files_folder_id",
                table: "MediaFiles",
                newName: "IX_MediaFiles_folder_id");

            migrationBuilder.RenameIndex(
                name: "IX_media_access_grants_tenant_id",
                table: "MediaAccessGrants",
                newName: "IX_MediaAccessGrants_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_media_access_grants_media_file_id",
                table: "MediaAccessGrants",
                newName: "IX_MediaAccessGrants_media_file_id");

            migrationBuilder.RenameIndex(
                name: "IX_media_access_grants_granted_to_user_id_media_file_id",
                table: "MediaAccessGrants",
                newName: "IX_MediaAccessGrants_granted_to_user_id_media_file_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Medias",
                table: "Medias",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MediaFolders",
                table: "MediaFolders",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MediaFiles",
                table: "MediaFiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MediaAccessGrants",
                table: "MediaAccessGrants",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_MediaAccessGrants_MediaFiles_media_file_id",
                table: "MediaAccessGrants",
                column: "media_file_id",
                principalTable: "MediaFiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaFiles_MediaFolders_folder_id",
                table: "MediaFiles",
                column: "folder_id",
                principalTable: "MediaFolders",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaFolders_MediaFolders_parent_folder_id",
                table: "MediaFolders",
                column: "parent_folder_id",
                principalTable: "MediaFolders",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
