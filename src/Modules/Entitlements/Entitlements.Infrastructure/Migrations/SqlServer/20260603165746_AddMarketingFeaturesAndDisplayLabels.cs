using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddMarketingFeaturesAndDisplayLabels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsMarketingOnly",
                table: "Features",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DisplayLabelAr",
                table: "EditionFeatures",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DisplayLabelEn",
                table: "EditionFeatures",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Features_Category",
                table: "Features",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_Category",
                table: "Editions",
                column: "Category");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Features_Category",
                table: "Features");

            migrationBuilder.DropIndex(
                name: "IX_Editions_Category",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "IsMarketingOnly",
                table: "Features");

            migrationBuilder.DropColumn(
                name: "DisplayLabelAr",
                table: "EditionFeatures");

            migrationBuilder.DropColumn(
                name: "DisplayLabelEn",
                table: "EditionFeatures");
        }
    }
}
