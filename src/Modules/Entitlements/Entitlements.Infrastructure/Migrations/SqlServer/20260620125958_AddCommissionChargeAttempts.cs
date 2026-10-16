using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCommissionChargeAttempts type.
    /// </summary>
    public partial class AddCommissionChargeAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CommissionChargeAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CommissionInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    Gateway = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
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
                    table.PrimaryKey("PK_CommissionChargeAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionChargeAttempts_CommissionInvoices_CommissionInvoiceId",
                        column: x => x.CommissionInvoiceId,
                        principalTable: "CommissionInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_CommissionInvoiceId_Sequence",
                table: "CommissionChargeAttempts",
                columns: new[] { "CommissionInvoiceId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_GatewayOrderId",
                table: "CommissionChargeAttempts",
                column: "GatewayOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_GatewayTransactionId",
                table: "CommissionChargeAttempts",
                column: "GatewayTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_IdempotencyKey",
                table: "CommissionChargeAttempts",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_IsDeleted",
                table: "CommissionChargeAttempts",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_Status_ChargeStartedAt",
                table: "CommissionChargeAttempts",
                columns: new[] { "Status", "ChargeStartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionChargeAttempts_TenantId",
                table: "CommissionChargeAttempts",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommissionChargeAttempts");
        }
    }
}
