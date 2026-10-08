using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddStripeColumnsAndPromoRework type.
    /// </summary>
    public partial class AddStripeColumnsAndPromoRework : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "StripeProductId",
                table: "Editions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DurationMonths",
                table: "EditionPromotions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DurationType",
                table: "EditionPromotions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "LastSyncedAt",
                table: "EditionPromotions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StripeCouponId",
                table: "EditionPromotions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StripePromotionCodeId",
                table: "EditionPromotions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SyncError",
                table: "EditionPromotions",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SyncStatus",
                table: "EditionPromotions",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "StripePriceId",
                table: "EditionPrices",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OperationalAlerts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Severity = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RecommendedAction = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolvedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationalAlerts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PromotionRedemptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PromotionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmailHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RedeemedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromotionRedemptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PromotionRedemptions_EditionPromotions_PromotionId",
                        column: x => x.PromotionId,
                        principalTable: "EditionPromotions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_StripeCouponId",
                table: "EditionPromotions",
                column: "StripeCouponId");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_SyncStatus",
                table: "EditionPromotions",
                column: "SyncStatus");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_CreatedAt",
                table: "OperationalAlerts",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_Severity",
                table: "OperationalAlerts",
                column: "Severity");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_Status",
                table: "OperationalAlerts",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_Type",
                table: "OperationalAlerts",
                column: "Type");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_PromotionId",
                table: "PromotionRedemptions",
                column: "PromotionId");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_PromotionId_EmailHash",
                table: "PromotionRedemptions",
                columns: new[] { "PromotionId", "EmailHash" });

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_RedeemedAt",
                table: "PromotionRedemptions",
                column: "RedeemedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_TenantId",
                table: "PromotionRedemptions",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OperationalAlerts");

            migrationBuilder.DropTable(
                name: "PromotionRedemptions");

            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_StripeCouponId",
                table: "EditionPromotions");

            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_SyncStatus",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "StripeProductId",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "DurationMonths",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "DurationType",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "LastSyncedAt",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "StripeCouponId",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "StripePromotionCodeId",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "SyncError",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "SyncStatus",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "StripePriceId",
                table: "EditionPrices");
        }
    }
}
