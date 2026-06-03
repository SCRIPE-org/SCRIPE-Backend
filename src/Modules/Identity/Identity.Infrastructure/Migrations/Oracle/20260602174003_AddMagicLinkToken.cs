using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddMagicLinkToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "MAGICLINKTOKENEXPIRY",
                table: "ADMINS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MAGICLINKTOKENHASH",
                table: "ADMINS",
                type: "VARCHAR2(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_MAGICLINKTOKENHASH",
                table: "ADMINS",
                column: "MAGICLINKTOKENHASH");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ADMINS_MAGICLINKTOKENHASH",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "MAGICLINKTOKENEXPIRY",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "MAGICLINKTOKENHASH",
                table: "ADMINS");
        }
    }
}
