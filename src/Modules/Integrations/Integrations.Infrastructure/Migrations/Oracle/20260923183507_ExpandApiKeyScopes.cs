using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the ExpandApiKeyScopes type.
    /// </summary>
    public partial class ExpandApiKeyScopes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "SCOPES",
                table: "API_KEYS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "PREVIOUS_SCOPES",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "NEW_SCOPES",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(4000)",
                oldMaxLength: 4000);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "SCOPES",
                table: "API_KEYS",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "PREVIOUS_SCOPES",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "NEW_SCOPES",
                table: "API_KEY_SCOPE_CHANGE_LOGS",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");
        }
    }
}
