using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddPricingAndCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AdjustmentAmount",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseAmount",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "TenantSubscriptions",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRateToUsd",
                table: "TenantSubscriptions",
                type: "decimal(18,6)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalAmount",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalAmountUsd",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "EditionPrices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EditionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    BillingCycle = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EditionPrices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EditionPrices_Editions_EditionId",
                        column: x => x.EditionId,
                        principalTable: "Editions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OverrideCostAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OverrideId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AmountUsd = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_OverrideCostAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OverrideCostAdjustments_TenantFeatureOverrides_OverrideId",
                        column: x => x.OverrideId,
                        principalTable: "TenantFeatureOverrides",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_EditionId",
                table: "EditionPrices",
                column: "EditionId");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_EditionId_Currency_BillingCycle",
                table: "EditionPrices",
                columns: new[] { "EditionId", "Currency", "BillingCycle" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_IsDeleted",
                table: "EditionPrices",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_IsDeleted",
                table: "OverrideCostAdjustments",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_OverrideId",
                table: "OverrideCostAdjustments",
                column: "OverrideId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EditionPrices");

            migrationBuilder.DropTable(
                name: "OverrideCostAdjustments");

            migrationBuilder.DropColumn(
                name: "AdjustmentAmount",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "BaseAmount",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "ExchangeRateToUsd",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "TotalAmount",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "TotalAmountUsd",
                table: "TenantSubscriptions");
        }
    }
}
