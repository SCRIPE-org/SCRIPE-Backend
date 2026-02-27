using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class FallbackEdition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExpiryBehavior",
                table: "TenantSubscriptions",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "FallbackEditionId",
                table: "Editions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Editions_FallbackEditionId",
                table: "Editions",
                column: "FallbackEditionId");

            migrationBuilder.AddForeignKey(
                name: "FK_Editions_Editions_FallbackEditionId",
                table: "Editions",
                column: "FallbackEditionId",
                principalTable: "Editions",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Editions_Editions_FallbackEditionId",
                table: "Editions");

            migrationBuilder.DropIndex(
                name: "IX_Editions_FallbackEditionId",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "ExpiryBehavior",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "FallbackEditionId",
                table: "Editions");
        }
    }
}
