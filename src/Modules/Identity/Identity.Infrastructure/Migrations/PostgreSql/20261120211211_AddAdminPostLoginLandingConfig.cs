using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddAdminPostLoginLandingConfig : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "default_landing_target",
                schema: "identity",
                table: "roles",
                type: "character varying(128)",
                unicode: false,
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_landing_enforced",
                schema: "identity",
                table: "roles",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AlterColumn<int>(
                name: "schema_version",
                schema: "identity",
                table: "admin_preferences",
                type: "integer",
                nullable: false,
                defaultValue: 5,
                oldClrType: typeof(int),
                oldType: "integer"
            );

            migrationBuilder.AddColumn<string>(
                name: "startup_preferences_json",
                schema: "identity",
                table: "admin_preferences",
                type: "character varying(4000)",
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
                name: "default_landing_target",
                schema: "identity",
                table: "roles"
            );

            migrationBuilder.DropColumn(
                name: "is_landing_enforced",
                schema: "identity",
                table: "roles"
            );

            migrationBuilder.DropColumn(
                name: "startup_preferences_json",
                schema: "identity",
                table: "admin_preferences"
            );

            migrationBuilder.AlterColumn<int>(
                name: "schema_version",
                schema: "identity",
                table: "admin_preferences",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldDefaultValue: 5
            );
        }
    }
}
