using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class UpdateIssues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_edition_id_promo_code",
                table: "EditionPromotions");

            migrationBuilder.AddColumn<int>(
                name: "max_active_subscriptions",
                table: "Editions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_edition_id_promo_code",
                table: "EditionPromotions",
                columns: new[] { "edition_id", "promo_code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_edition_id_promo_code",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "max_active_subscriptions",
                table: "Editions");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_edition_id_promo_code",
                table: "EditionPromotions",
                columns: new[] { "edition_id", "promo_code" },
                unique: true,
                filter: "\"PromoCode\" IS NOT NULL");
        }
    }
}
