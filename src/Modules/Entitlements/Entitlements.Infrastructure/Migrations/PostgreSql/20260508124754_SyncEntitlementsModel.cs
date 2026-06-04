using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class SyncEntitlementsModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CommissionLedgerEntries_CommissionInvoices_commission_invo~1",
                table: "CommissionLedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_CommissionLedgerEntries_commission_invoice_id1",
                table: "CommissionLedgerEntries");

            migrationBuilder.DropColumn(
                name: "commission_invoice_id1",
                table: "CommissionLedgerEntries");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "commission_invoice_id1",
                table: "CommissionLedgerEntries",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_commission_invoice_id1",
                table: "CommissionLedgerEntries",
                column: "commission_invoice_id1");

            migrationBuilder.AddForeignKey(
                name: "FK_CommissionLedgerEntries_CommissionInvoices_commission_invo~1",
                table: "CommissionLedgerEntries",
                column: "commission_invoice_id1",
                principalTable: "CommissionInvoices",
                principalColumn: "id");
        }
    }
}
