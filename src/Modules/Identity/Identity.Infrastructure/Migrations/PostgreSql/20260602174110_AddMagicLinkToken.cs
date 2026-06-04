using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddMagicLinkToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "magic_link_token_expiry",
                table: "admins",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "magic_link_token_hash",
                table: "admins",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_admins_magic_link_token_hash",
                table: "admins",
                column: "magic_link_token_hash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_admins_magic_link_token_hash",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "magic_link_token_expiry",
                table: "admins");

            migrationBuilder.DropColumn(
                name: "magic_link_token_hash",
                table: "admins");
        }
    }
}
