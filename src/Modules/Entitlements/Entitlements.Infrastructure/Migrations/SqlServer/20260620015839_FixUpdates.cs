using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the FixUpdates type.
    /// </summary>
    public partial class FixUpdates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RecurringBillingAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Gateway = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BillingPeriodEndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    GatewayOrderId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    GatewayTransactionId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ChargeStartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastReconciledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConcurrencyStamp = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    table.PrimaryKey("PK_RecurringBillingAttempts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_Gateway_Status_ChargeStartedAt",
                table: "RecurringBillingAttempts",
                columns: new[] { "Gateway", "Status", "ChargeStartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_GatewayOrderId",
                table: "RecurringBillingAttempts",
                column: "GatewayOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_GatewayTransactionId",
                table: "RecurringBillingAttempts",
                column: "GatewayTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_IdempotencyKey",
                table: "RecurringBillingAttempts",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_IsDeleted",
                table: "RecurringBillingAttempts",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_SubscriptionId_BillingPeriodEndUtc",
                table: "RecurringBillingAttempts",
                columns: new[] { "SubscriptionId", "BillingPeriodEndUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RecurringBillingAttempts_TenantId",
                table: "RecurringBillingAttempts",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecurringBillingAttempts");
        }
    }
}
