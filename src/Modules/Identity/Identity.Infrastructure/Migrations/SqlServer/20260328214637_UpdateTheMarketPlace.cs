using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class UpdateTheMarketPlace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LoginThemes_RequiredEdition",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "RequiredEdition",
                table: "LoginThemes");

            migrationBuilder.AddColumn<bool>(
                name: "IsAlsoBuyable",
                table: "LoginThemes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MinTierLevel",
                table: "LoginThemes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "Price",
                table: "LoginThemes",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PriceCurrency",
                table: "LoginThemes",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PricingType",
                table: "LoginThemes",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "LoginThemePurchases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LoginThemeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchasedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaidAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    TransactionRef = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PurchasedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsRefunded = table.Column<bool>(type: "bit", nullable: false),
                    RefundedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoginThemePurchases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LoginThemePurchases_LoginThemes_LoginThemeId",
                        column: x => x.LoginThemeId,
                        principalTable: "LoginThemes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_MinTierLevel",
                table: "LoginThemes",
                column: "MinTierLevel");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_PricingType",
                table: "LoginThemes",
                column: "PricingType");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemePurchases_LoginThemeId",
                table: "LoginThemePurchases",
                column: "LoginThemeId");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemePurchases_TenantId",
                table: "LoginThemePurchases",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemePurchases_TenantId_LoginThemeId",
                table: "LoginThemePurchases",
                columns: new[] { "TenantId", "LoginThemeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LoginThemePurchases");

            migrationBuilder.DropIndex(
                name: "IX_LoginThemes_MinTierLevel",
                table: "LoginThemes");

            migrationBuilder.DropIndex(
                name: "IX_LoginThemes_PricingType",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "IsAlsoBuyable",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "MinTierLevel",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "Price",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "PriceCurrency",
                table: "LoginThemes");

            migrationBuilder.DropColumn(
                name: "PricingType",
                table: "LoginThemes");

            migrationBuilder.AddColumn<string>(
                name: "RequiredEdition",
                table: "LoginThemes",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoginThemes_RequiredEdition",
                table: "LoginThemes",
                column: "RequiredEdition");
        }
    }
}
