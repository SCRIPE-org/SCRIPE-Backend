using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddAdminPostLoginLandingConfig : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DefaultLandingTarget",
                schema: "identity",
                table: "Roles",
                type: "varchar(128)",
                unicode: false,
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsLandingEnforced",
                schema: "identity",
                table: "Roles",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AlterColumn<int>(
                name: "SchemaVersion",
                schema: "identity",
                table: "AdminPreferences",
                type: "int",
                nullable: false,
                defaultValue: 5,
                oldClrType: typeof(int),
                oldType: "int"
            );

            migrationBuilder.AddColumn<string>(
                name: "StartupPreferencesJson",
                schema: "identity",
                table: "AdminPreferences",
                type: "varchar(4000)",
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
                name: "DefaultLandingTarget",
                schema: "identity",
                table: "Roles"
            );

            migrationBuilder.DropColumn(
                name: "IsLandingEnforced",
                schema: "identity",
                table: "Roles"
            );

            migrationBuilder.DropColumn(
                name: "StartupPreferencesJson",
                schema: "identity",
                table: "AdminPreferences"
            );

            migrationBuilder.AlterColumn<int>(
                name: "SchemaVersion",
                schema: "identity",
                table: "AdminPreferences",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 5
            );
        }
    }
}
