using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddDunningNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantFeatureOverrides_TenantId_FeatureId",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropIndex(
                name: "IX_OverrideCostAdjustments_OverrideId",
                table: "OverrideCostAdjustments");

            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_EditionId_PromoCode",
                table: "EditionPromotions");

            migrationBuilder.AlterColumn<string>(
                name: "GatewayResponse",
                table: "PaymentTransactions",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "DunningNotifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Stage = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SentToEmail = table.Column<string>(type: "nvarchar(max)", nullable: true),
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
                    table.PrimaryKey("PK_DunningNotifications", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_TenantId_FeatureId",
                table: "TenantFeatureOverrides",
                columns: new[] { "TenantId", "FeatureId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_OverrideId",
                table: "OverrideCostAdjustments",
                column: "OverrideId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EditionId_PromoCode",
                table: "EditionPromotions",
                columns: new[] { "EditionId", "PromoCode" },
                unique: true,
                filter: "\"PromoCode\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DunningNotifications");

            migrationBuilder.DropIndex(
                name: "IX_TenantFeatureOverrides_TenantId_FeatureId",
                table: "TenantFeatureOverrides");

            migrationBuilder.DropIndex(
                name: "IX_OverrideCostAdjustments_OverrideId",
                table: "OverrideCostAdjustments");

            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_EditionId_PromoCode",
                table: "EditionPromotions");

            migrationBuilder.AlterColumn<string>(
                name: "GatewayResponse",
                table: "PaymentTransactions",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(4000)",
                oldMaxLength: 4000,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_TenantId_FeatureId",
                table: "TenantFeatureOverrides",
                columns: new[] { "TenantId", "FeatureId" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_OverrideId",
                table: "OverrideCostAdjustments",
                column: "OverrideId",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EditionId_PromoCode",
                table: "EditionPromotions",
                columns: new[] { "EditionId", "PromoCode" },
                unique: true,
                filter: "[PromoCode] IS NOT NULL AND [IsDeleted] = 0");
        }
    }
}
