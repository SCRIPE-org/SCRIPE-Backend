using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddMarketingFeaturesAndDisplayLabels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_marketing_only",
                table: "Features",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "display_label_ar",
                table: "EditionFeatures",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "display_label_en",
                table: "EditionFeatures",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Features_category",
                table: "Features",
                column: "category");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_category",
                table: "Editions",
                column: "category");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Features_category",
                table: "Features");

            migrationBuilder.DropIndex(
                name: "IX_Editions_category",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "is_marketing_only",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "display_label_ar",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "display_label_en",
                table: "EditionFeatures");
        }
    }
}
