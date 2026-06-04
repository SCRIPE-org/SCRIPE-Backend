using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class TenantCreationStepper : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_admins_email",
                table: "admins");

            migrationBuilder.AlterColumn<string>(
                name: "email",
                table: "admins",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "account_setup_token_expiry",
                table: "admins",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "account_setup_token_hash",
                table: "admins",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_account_activated",
                table: "admins",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_admins_account_setup_token_hash",
                table: "admins",
                column: "account_setup_token_hash");

            migrationBuilder.CreateIndex(
                name: "IX_admins_tenant_id_email",
                table: "admins",
                columns: new[] { "tenant_id", "email" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_admins_account_setup_token_hash",
                table: "admins");

            migrationBuilder.DropIndex(
                name: "IX_admins_tenant_id_email",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "account_setup_token_expiry",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "account_setup_token_hash",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "is_account_activated",
                table: "admins");

            migrationBuilder.AlterColumn<string>(
                name: "email",
                table: "admins",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.CreateIndex(
                name: "IX_admins_email",
                table: "admins",
                column: "email",
                unique: true);
        }
    }
}
