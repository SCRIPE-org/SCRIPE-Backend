using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the UpdateQrLoginSessionInheritance type.
    /// </summary>
    public partial class UpdateQrLoginSessionInheritance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "QRLOGINSESSIONS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "QRLOGINSESSIONS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "QRLOGINSESSIONS",
                type: "RAW(16)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "QRLOGINSESSIONS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "QRLOGINSESSIONS");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "QRLOGINSESSIONS");
        }
    }
}
