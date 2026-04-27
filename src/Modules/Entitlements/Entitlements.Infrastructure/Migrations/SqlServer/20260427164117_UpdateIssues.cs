using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class UpdateIssues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_EditionId_PromoCode",
                table: "EditionPromotions");

            migrationBuilder.AddColumn<int>(
                name: "MaxActiveSubscriptions",
                table: "Editions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EditionId_PromoCode",
                table: "EditionPromotions",
                columns: new[] { "EditionId", "PromoCode" },
                unique: true,
                filter: "[PromoCode] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_EditionId_PromoCode",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "MaxActiveSubscriptions",
                table: "Editions");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EditionId_PromoCode",
                table: "EditionPromotions",
                columns: new[] { "EditionId", "PromoCode" },
                unique: true,
                filter: "\"PromoCode\" IS NOT NULL");
        }
    }
}
