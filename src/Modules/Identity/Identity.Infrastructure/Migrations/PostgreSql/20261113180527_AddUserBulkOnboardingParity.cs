using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddUserBulkOnboardingParity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "account_setup_token_expiry",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "account_setup_token_hash",
                schema: "identity",
                table: "users",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "is_account_activated",
                schema: "identity",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "must_change_password",
                schema: "identity",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "account_setup_token_expiry",
                schema: "identity",
                table: "users"
            );

            migrationBuilder.DropColumn(
                name: "account_setup_token_hash",
                schema: "identity",
                table: "users"
            );

            migrationBuilder.DropColumn(
                name: "is_account_activated",
                schema: "identity",
                table: "users"
            );

            migrationBuilder.DropColumn(
                name: "must_change_password",
                schema: "identity",
                table: "users"
            );
        }
    }
}
