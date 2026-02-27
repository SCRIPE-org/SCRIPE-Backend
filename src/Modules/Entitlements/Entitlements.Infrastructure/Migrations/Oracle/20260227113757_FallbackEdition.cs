using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class FallbackEdition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EXPIRYBEHAVIOR",
                table: "TenantSubscriptions",
                type: "NVARCHAR2(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "FALLBACKEDITIONID",
                table: "Editions",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Editions_FALLBACKEDITIONID",
                table: "Editions",
                column: "FALLBACKEDITIONID");

            migrationBuilder.AddForeignKey(
                name: "FK_Editions_Editions_FALLBACKEDITIONID",
                table: "Editions",
                column: "FALLBACKEDITIONID",
                principalTable: "Editions",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Editions_Editions_FALLBACKEDITIONID",
                table: "Editions");

            migrationBuilder.DropIndex(
                name: "IX_Editions_FALLBACKEDITIONID",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "EXPIRYBEHAVIOR",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "FALLBACKEDITIONID",
                table: "Editions");
        }
    }
}
