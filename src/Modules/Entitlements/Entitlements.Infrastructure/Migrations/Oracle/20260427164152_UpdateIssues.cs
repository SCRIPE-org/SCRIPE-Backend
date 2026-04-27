using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class UpdateIssues : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_EDITIONID_PROMOCODE",
                table: "EditionPromotions");

            migrationBuilder.AddColumn<int>(
                name: "MAXACTIVESUBSCRIPTIONS",
                table: "Editions",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EDITIONID_PROMOCODE",
                table: "EditionPromotions",
                columns: new[] { "EDITIONID", "PROMOCODE" },
                unique: true,
                filter: "\"PROMOCODE\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_EDITIONID_PROMOCODE",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "MAXACTIVESUBSCRIPTIONS",
                table: "Editions");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EDITIONID_PROMOCODE",
                table: "EditionPromotions",
                columns: new[] { "EDITIONID", "PROMOCODE" },
                unique: true,
                filter: "\"PromoCode\" IS NOT NULL");
        }
    }
}
