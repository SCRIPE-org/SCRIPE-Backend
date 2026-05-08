using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class SyncEntitlementsModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CommissionLedgerEntries_CommissionInvoices_COMMISSIONINVOICEID1",
                table: "CommissionLedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_CommissionLedgerEntries_COMMISSIONINVOICEID1",
                table: "CommissionLedgerEntries");

            migrationBuilder.DropColumn(
                name: "COMMISSIONINVOICEID1",
                table: "CommissionLedgerEntries");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "COMMISSIONINVOICEID1",
                table: "CommissionLedgerEntries",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_COMMISSIONINVOICEID1",
                table: "CommissionLedgerEntries",
                column: "COMMISSIONINVOICEID1");

            migrationBuilder.AddForeignKey(
                name: "FK_CommissionLedgerEntries_CommissionInvoices_COMMISSIONINVOICEID1",
                table: "CommissionLedgerEntries",
                column: "COMMISSIONINVOICEID1",
                principalTable: "CommissionInvoices",
                principalColumn: "ID");
        }
    }
}
