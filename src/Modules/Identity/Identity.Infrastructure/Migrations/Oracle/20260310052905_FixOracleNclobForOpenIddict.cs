using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class FixOracleNclobForOpenIddict : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Properties",
                table: "OpenIddictTokens",
                type: "NCLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(2000)",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Payload",
                table: "OpenIddictTokens",
                type: "NCLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(2000)",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Resources",
                table: "OpenIddictScopes",
                type: "NCLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(2000)",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Properties",
                table: "OpenIddictScopes",
                type: "NCLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(2000)",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Scopes",
                table: "OpenIddictAuthorizations",
                type: "NCLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(2000)",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Properties",
                table: "OpenIddictAuthorizations",
                type: "NCLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(2000)",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Requirements",
                table: "OpenIddictApplications",
                type: "NCLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(2000)",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "RedirectUris",
                table: "OpenIddictApplications",
                type: "NCLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(2000)",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Properties",
                table: "OpenIddictApplications",
                type: "NCLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(2000)",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "PostLogoutRedirectUris",
                table: "OpenIddictApplications",
                type: "NCLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(2000)",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Permissions",
                table: "OpenIddictApplications",
                type: "NCLOB",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(2000)",
                oldNullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Properties",
                table: "OpenIddictTokens",
                type: "NVARCHAR2(2000)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NCLOB",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Payload",
                table: "OpenIddictTokens",
                type: "NVARCHAR2(2000)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NCLOB",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Resources",
                table: "OpenIddictScopes",
                type: "NVARCHAR2(2000)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NCLOB",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Properties",
                table: "OpenIddictScopes",
                type: "NVARCHAR2(2000)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NCLOB",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Scopes",
                table: "OpenIddictAuthorizations",
                type: "NVARCHAR2(2000)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NCLOB",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Properties",
                table: "OpenIddictAuthorizations",
                type: "NVARCHAR2(2000)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NCLOB",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Requirements",
                table: "OpenIddictApplications",
                type: "NVARCHAR2(2000)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NCLOB",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "RedirectUris",
                table: "OpenIddictApplications",
                type: "NVARCHAR2(2000)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NCLOB",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Properties",
                table: "OpenIddictApplications",
                type: "NVARCHAR2(2000)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NCLOB",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "PostLogoutRedirectUris",
                table: "OpenIddictApplications",
                type: "NVARCHAR2(2000)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NCLOB",
                oldNullable: true
            );

            migrationBuilder.AlterColumn<string>(
                name: "Permissions",
                table: "OpenIddictApplications",
                type: "NVARCHAR2(2000)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "NCLOB",
                oldNullable: true
            );
        }
    }
}
