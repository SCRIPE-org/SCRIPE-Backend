using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddMarketingFeaturesAndDisplayLabels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ISMARKETINGONLY",
                table: "Features",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DISPLAYLABELAR",
                table: "EditionFeatures",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DISPLAYLABELEN",
                table: "EditionFeatures",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Features_CATEGORY",
                table: "Features",
                column: "CATEGORY");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_CATEGORY",
                table: "Editions",
                column: "CATEGORY");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Features_CATEGORY",
                table: "Features");

            migrationBuilder.DropIndex(
                name: "IX_Editions_CATEGORY",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "ISMARKETINGONLY",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "DISPLAYLABELAR",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "DISPLAYLABELEN",
                table: "EditionFeatures");
        }
    }
}
