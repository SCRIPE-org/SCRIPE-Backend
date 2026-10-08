using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.Oracle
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
                name: "FK_MediaAccessGrants_MediaFiles_MEDIAFILEID",
                table: "MediaAccessGrants");

            migrationBuilder.DropForeignKey(
                name: "FK_MediaFiles_MediaFolders_FOLDERID",
                table: "MediaFiles");

            migrationBuilder.DropForeignKey(
                name: "FK_MediaFolders_MediaFolders_PARENTFOLDERID",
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
                newName: "MEDIAS");

            migrationBuilder.RenameTable(
                name: "MediaFolders",
                newName: "MEDIA_FOLDERS");

            migrationBuilder.RenameTable(
                name: "MediaFiles",
                newName: "MEDIA_FILES");

            migrationBuilder.RenameTable(
                name: "MediaAccessGrants",
                newName: "MEDIA_ACCESS_GRANTS");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "MEDIAS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "MEDIAS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "MEDIAS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "MEDIAS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "MEDIAS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "MEDIAS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "MEDIAS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "MEDIAS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "MEDIA_FOLDERS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PARENTFOLDERID",
                table: "MEDIA_FOLDERS",
                newName: "PARENT_FOLDER_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "MEDIA_FOLDERS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "MEDIA_FOLDERS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "MEDIA_FOLDERS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "MEDIA_FOLDERS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "MEDIA_FOLDERS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "MEDIA_FOLDERS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "MEDIA_FOLDERS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "MEDIA_FOLDERS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_MediaFolders_TENANTID",
                table: "MEDIA_FOLDERS",
                newName: "IX_MEDIA_FOLDERS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MediaFolders_PARENTFOLDERID",
                table: "MEDIA_FOLDERS",
                newName: "IX_MEDIA_FOLDERS_PARENT_FOLDER_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "MEDIA_FILES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STORAGEPATH",
                table: "MEDIA_FILES",
                newName: "STORAGE_PATH");

            migrationBuilder.RenameColumn(
                name: "PUBLICURL",
                table: "MEDIA_FILES",
                newName: "PUBLIC_URL");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "MEDIA_FILES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "MEDIA_FILES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "MEDIA_FILES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "MEDIA_FILES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FOLDERID",
                table: "MEDIA_FILES",
                newName: "FOLDER_ID");

            migrationBuilder.RenameColumn(
                name: "FILENAME",
                table: "MEDIA_FILES",
                newName: "FILE_NAME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "MEDIA_FILES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "MEDIA_FILES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "MEDIA_FILES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "MEDIA_FILES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONTENTTYPE",
                table: "MEDIA_FILES",
                newName: "CONTENT_TYPE");

            migrationBuilder.RenameIndex(
                name: "IX_MediaFiles_TENANTID",
                table: "MEDIA_FILES",
                newName: "IX_MEDIA_FILES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MediaFiles_FOLDERID",
                table: "MEDIA_FILES",
                newName: "IX_MEDIA_FILES_FOLDER_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MEDIAFILEID",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "MEDIA_FILE_ID");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRANTEDTOUSERID",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "GRANTED_TO_USER_ID");

            migrationBuilder.RenameColumn(
                name: "EXPIRESAT",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "EXPIRES_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_MediaAccessGrants_TENANTID",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "IX_MEDIA_ACCESS_GRANTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MediaAccessGrants_MEDIAFILEID",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "IX_MEDIA_ACCESS_GRANTS_MEDIA_FILE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MediaAccessGrants_GRANTEDTOUSERID_MEDIAFILEID",
                table: "MEDIA_ACCESS_GRANTS",
                newName: "IX_MEDIA_ACCESS_GRANTS_GRANTED_TO_USER_ID_MEDIA_FILE_ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MEDIAS",
                table: "MEDIAS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MEDIA_FOLDERS",
                table: "MEDIA_FOLDERS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MEDIA_FILES",
                table: "MEDIA_FILES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MEDIA_ACCESS_GRANTS",
                table: "MEDIA_ACCESS_GRANTS",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_MEDIA_ACCESS_GRANTS_MEDIA_FILES_MEDIA_FILE_ID",
                table: "MEDIA_ACCESS_GRANTS",
                column: "MEDIA_FILE_ID",
                principalTable: "MEDIA_FILES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MEDIA_FILES_MEDIA_FOLDERS_FOLDER_ID",
                table: "MEDIA_FILES",
                column: "FOLDER_ID",
                principalTable: "MEDIA_FOLDERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_MEDIA_FOLDERS_MEDIA_FOLDERS_PARENT_FOLDER_ID",
                table: "MEDIA_FOLDERS",
                column: "PARENT_FOLDER_ID",
                principalTable: "MEDIA_FOLDERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MEDIA_ACCESS_GRANTS_MEDIA_FILES_MEDIA_FILE_ID",
                table: "MEDIA_ACCESS_GRANTS");

            migrationBuilder.DropForeignKey(
                name: "FK_MEDIA_FILES_MEDIA_FOLDERS_FOLDER_ID",
                table: "MEDIA_FILES");

            migrationBuilder.DropForeignKey(
                name: "FK_MEDIA_FOLDERS_MEDIA_FOLDERS_PARENT_FOLDER_ID",
                table: "MEDIA_FOLDERS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MEDIAS",
                table: "MEDIAS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MEDIA_FOLDERS",
                table: "MEDIA_FOLDERS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MEDIA_FILES",
                table: "MEDIA_FILES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MEDIA_ACCESS_GRANTS",
                table: "MEDIA_ACCESS_GRANTS");

            migrationBuilder.RenameTable(
                name: "MEDIAS",
                newName: "Medias");

            migrationBuilder.RenameTable(
                name: "MEDIA_FOLDERS",
                newName: "MediaFolders");

            migrationBuilder.RenameTable(
                name: "MEDIA_FILES",
                newName: "MediaFiles");

            migrationBuilder.RenameTable(
                name: "MEDIA_ACCESS_GRANTS",
                newName: "MediaAccessGrants");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Medias",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Medias",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Medias",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Medias",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Medias",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Medias",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Medias",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Medias",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "MediaFolders",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PARENT_FOLDER_ID",
                table: "MediaFolders",
                newName: "PARENTFOLDERID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "MediaFolders",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "MediaFolders",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "MediaFolders",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "MediaFolders",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "MediaFolders",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "MediaFolders",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "MediaFolders",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "MediaFolders",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_MEDIA_FOLDERS_TENANT_ID",
                table: "MediaFolders",
                newName: "IX_MediaFolders_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_MEDIA_FOLDERS_PARENT_FOLDER_ID",
                table: "MediaFolders",
                newName: "IX_MediaFolders_PARENTFOLDERID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "MediaFiles",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "STORAGE_PATH",
                table: "MediaFiles",
                newName: "STORAGEPATH");

            migrationBuilder.RenameColumn(
                name: "PUBLIC_URL",
                table: "MediaFiles",
                newName: "PUBLICURL");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "MediaFiles",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "MediaFiles",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "MediaFiles",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "MediaFiles",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FOLDER_ID",
                table: "MediaFiles",
                newName: "FOLDERID");

            migrationBuilder.RenameColumn(
                name: "FILE_NAME",
                table: "MediaFiles",
                newName: "FILENAME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "MediaFiles",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "MediaFiles",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "MediaFiles",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "MediaFiles",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONTENT_TYPE",
                table: "MediaFiles",
                newName: "CONTENTTYPE");

            migrationBuilder.RenameIndex(
                name: "IX_MEDIA_FILES_TENANT_ID",
                table: "MediaFiles",
                newName: "IX_MediaFiles_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_MEDIA_FILES_FOLDER_ID",
                table: "MediaFiles",
                newName: "IX_MediaFiles_FOLDERID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "MediaAccessGrants",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "MediaAccessGrants",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "MediaAccessGrants",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MEDIA_FILE_ID",
                table: "MediaAccessGrants",
                newName: "MEDIAFILEID");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "MediaAccessGrants",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "MediaAccessGrants",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "GRANTED_TO_USER_ID",
                table: "MediaAccessGrants",
                newName: "GRANTEDTOUSERID");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_AT",
                table: "MediaAccessGrants",
                newName: "EXPIRESAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "MediaAccessGrants",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "MediaAccessGrants",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "MediaAccessGrants",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "MediaAccessGrants",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_MEDIA_ACCESS_GRANTS_TENANT_ID",
                table: "MediaAccessGrants",
                newName: "IX_MediaAccessGrants_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_MEDIA_ACCESS_GRANTS_MEDIA_FILE_ID",
                table: "MediaAccessGrants",
                newName: "IX_MediaAccessGrants_MEDIAFILEID");

            migrationBuilder.RenameIndex(
                name: "IX_MEDIA_ACCESS_GRANTS_GRANTED_TO_USER_ID_MEDIA_FILE_ID",
                table: "MediaAccessGrants",
                newName: "IX_MediaAccessGrants_GRANTEDTOUSERID_MEDIAFILEID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Medias",
                table: "Medias",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MediaFolders",
                table: "MediaFolders",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MediaFiles",
                table: "MediaFiles",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MediaAccessGrants",
                table: "MediaAccessGrants",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_MediaAccessGrants_MediaFiles_MEDIAFILEID",
                table: "MediaAccessGrants",
                column: "MEDIAFILEID",
                principalTable: "MediaFiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaFiles_MediaFolders_FOLDERID",
                table: "MediaFiles",
                column: "FOLDERID",
                principalTable: "MediaFolders",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaFolders_MediaFolders_PARENTFOLDERID",
                table: "MediaFolders",
                column: "PARENTFOLDERID",
                principalTable: "MediaFolders",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
