using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddMagicLinkToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "MagicLinkTokenExpiry",
                table: "Admins",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MagicLinkTokenHash",
                table: "Admins",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Admins_MagicLinkTokenHash",
                table: "Admins",
                column: "MagicLinkTokenHash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Admins_MagicLinkTokenHash",
                table: "Admins");

            migrationBuilder.DropColumn(
                name: "MagicLinkTokenExpiry",
                table: "Admins");

            migrationBuilder.DropColumn(
                name: "MagicLinkTokenHash",
                table: "Admins");
        }
    }
}
