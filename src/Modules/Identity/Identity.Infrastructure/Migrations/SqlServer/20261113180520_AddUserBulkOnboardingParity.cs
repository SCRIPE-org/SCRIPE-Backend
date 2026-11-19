using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddUserBulkOnboardingParity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AccountSetupTokenExpiry",
                schema: "identity",
                table: "Users",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "AccountSetupTokenHash",
                schema: "identity",
                table: "Users",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsAccountActivated",
                schema: "identity",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "MustChangePassword",
                schema: "identity",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: false
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AccountSetupTokenExpiry",
                schema: "identity",
                table: "Users"
            );

            migrationBuilder.DropColumn(
                name: "AccountSetupTokenHash",
                schema: "identity",
                table: "Users"
            );

            migrationBuilder.DropColumn(
                name: "IsAccountActivated",
                schema: "identity",
                table: "Users"
            );

            migrationBuilder.DropColumn(
                name: "MustChangePassword",
                schema: "identity",
                table: "Users"
            );
        }
    }
}
