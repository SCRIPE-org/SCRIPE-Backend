using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class SyncEntitlementsModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CommissionLedgerEntries_CommissionInvoices_CommissionInvoiceId1",
                table: "CommissionLedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_CommissionLedgerEntries_CommissionInvoiceId1",
                table: "CommissionLedgerEntries");

            migrationBuilder.DropColumn(
                name: "CommissionInvoiceId1",
                table: "CommissionLedgerEntries");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CommissionInvoiceId1",
                table: "CommissionLedgerEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_CommissionInvoiceId1",
                table: "CommissionLedgerEntries",
                column: "CommissionInvoiceId1");

            migrationBuilder.AddForeignKey(
                name: "FK_CommissionLedgerEntries_CommissionInvoices_CommissionInvoiceId1",
                table: "CommissionLedgerEntries",
                column: "CommissionInvoiceId1",
                principalTable: "CommissionInvoices",
                principalColumn: "Id");
        }
    }
}
