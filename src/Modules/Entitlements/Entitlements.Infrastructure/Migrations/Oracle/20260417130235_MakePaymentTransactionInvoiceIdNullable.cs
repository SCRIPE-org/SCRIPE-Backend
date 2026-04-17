using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class MakePaymentTransactionInvoiceIdNullable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PaymentTransactions_Invoices_INVOICEID",
                table: "PaymentTransactions");

            migrationBuilder.AlterColumn<Guid>(
                name: "INVOICEID",
                table: "PaymentTransactions",
                type: "RAW(16)",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "RAW(16)");

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentTransactions_Invoices_INVOICEID",
                table: "PaymentTransactions",
                column: "INVOICEID",
                principalTable: "Invoices",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PaymentTransactions_Invoices_INVOICEID",
                table: "PaymentTransactions");

            migrationBuilder.AlterColumn<Guid>(
                name: "INVOICEID",
                table: "PaymentTransactions",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "RAW(16)",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentTransactions_Invoices_INVOICEID",
                table: "PaymentTransactions",
                column: "INVOICEID",
                principalTable: "Invoices",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
