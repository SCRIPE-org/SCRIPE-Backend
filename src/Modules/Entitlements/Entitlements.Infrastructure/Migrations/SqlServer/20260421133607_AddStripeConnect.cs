using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddStripeConnect : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ConnectCommissionRate",
                table: "Editions",
                type: "decimal(5,4)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TenantStripeAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StripeAccountId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    AccountType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    OnboardingStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ChargesEnabled = table.Column<bool>(type: "bit", nullable: false),
                    PayoutsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    OnboardingCompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DisabledReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DefaultCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true),
                    CommissionRate = table.Column<decimal>(type: "decimal(5,4)", nullable: true),
                    PayoutDelayDays = table.Column<int>(type: "int", nullable: false),
                    LastPayoutAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TotalPayoutsAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TotalPayoutsCount = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_TenantStripeAccounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlatformCommissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserSubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantStripeAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StripePaymentIntentId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StripeTransferId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    StripeChargeId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    GrossAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CommissionAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CommissionRate = table.Column<decimal>(type: "decimal(5,4)", nullable: false),
                    NetAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CollectedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RefundedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RefundedAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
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
                    table.PrimaryKey("PK_PlatformCommissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PlatformCommissions_TenantStripeAccounts_TenantStripeAccountId",
                        column: x => x.TenantStripeAccountId,
                        principalTable: "TenantStripeAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PlatformCommissions_UserSubscriptions_UserSubscriptionId",
                        column: x => x.UserSubscriptionId,
                        principalTable: "UserSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_IsDeleted",
                table: "PlatformCommissions",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_Status",
                table: "PlatformCommissions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_StripePaymentIntentId",
                table: "PlatformCommissions",
                column: "StripePaymentIntentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_TenantId",
                table: "PlatformCommissions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_TenantId_CreatedAt",
                table: "PlatformCommissions",
                columns: new[] { "TenantId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_TenantStripeAccountId",
                table: "PlatformCommissions",
                column: "TenantStripeAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_UserSubscriptionId",
                table: "PlatformCommissions",
                column: "UserSubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_IsDeleted",
                table: "TenantStripeAccounts",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_OnboardingStatus",
                table: "TenantStripeAccounts",
                column: "OnboardingStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_StripeAccountId",
                table: "TenantStripeAccounts",
                column: "StripeAccountId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_TenantId",
                table: "TenantStripeAccounts",
                column: "TenantId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlatformCommissions");

            migrationBuilder.DropTable(
                name: "TenantStripeAccounts");

            migrationBuilder.DropColumn(
                name: "ConnectCommissionRate",
                table: "Editions");
        }
    }
}
