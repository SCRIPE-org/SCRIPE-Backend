using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddUserBulkOnboardingParity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ACCOUNT_SETUP_TOKEN_EXPIRY",
                schema: "IDENTITY",
                table: "USERS",
                type: "TIMESTAMP",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ACCOUNT_SETUP_TOKEN_HASH",
                schema: "IDENTITY",
                table: "USERS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "IS_ACCOUNT_ACTIVATED",
                schema: "IDENTITY",
                table: "USERS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<bool>(
                name: "MUST_CHANGE_PASSWORD",
                schema: "IDENTITY",
                table: "USERS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ACCOUNT_SETUP_TOKEN_EXPIRY",
                schema: "IDENTITY",
                table: "USERS"
            );

            migrationBuilder.DropColumn(
                name: "ACCOUNT_SETUP_TOKEN_HASH",
                schema: "IDENTITY",
                table: "USERS"
            );

            migrationBuilder.DropColumn(
                name: "IS_ACCOUNT_ACTIVATED",
                schema: "IDENTITY",
                table: "USERS"
            );

            migrationBuilder.DropColumn(
                name: "MUST_CHANGE_PASSWORD",
                schema: "IDENTITY",
                table: "USERS"
            );
        }
    }
}
