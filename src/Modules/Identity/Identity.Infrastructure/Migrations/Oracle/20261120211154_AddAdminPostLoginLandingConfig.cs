using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAdminPostLoginLandingConfig : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DEFAULT_LANDING_TARGET",
                schema: "IDENTITY",
                table: "ROLES",
                type: "VARCHAR2(128)",
                unicode: false,
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_LANDING_ENFORCED",
                schema: "IDENTITY",
                table: "ROLES",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AlterColumn<int>(
                name: "SCHEMA_VERSION",
                schema: "identity",
                table: "ADMIN_PREFERENCES",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 5,
                oldClrType: typeof(int),
                oldType: "NUMBER(10)"
            );

            migrationBuilder.AddColumn<string>(
                name: "STARTUP_PREFERENCES_JSON",
                schema: "identity",
                table: "ADMIN_PREFERENCES",
                type: "VARCHAR2(4000)",
                unicode: false,
                maxLength: 4000,
                nullable: true,
                defaultValue: "{}"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DEFAULT_LANDING_TARGET",
                schema: "IDENTITY",
                table: "ROLES"
            );

            migrationBuilder.DropColumn(
                name: "IS_LANDING_ENFORCED",
                schema: "IDENTITY",
                table: "ROLES"
            );

            migrationBuilder.DropColumn(
                name: "STARTUP_PREFERENCES_JSON",
                schema: "identity",
                table: "ADMIN_PREFERENCES"
            );

            migrationBuilder.AlterColumn<int>(
                name: "SCHEMA_VERSION",
                schema: "identity",
                table: "ADMIN_PREFERENCES",
                type: "NUMBER(10)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "NUMBER(10)",
                oldDefaultValue: 5
            );
        }
    }
}
