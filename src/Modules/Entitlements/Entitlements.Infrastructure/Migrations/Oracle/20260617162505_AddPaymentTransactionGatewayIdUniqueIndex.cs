using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddPaymentTransactionGatewayIdUniqueIndex type.
    /// </summary>
    public partial class AddPaymentTransactionGatewayIdUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentTransactions_GATEWAYTRANSACTIONID",
                table: "PaymentTransactions");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_GATEWAYTRANSACTIONID",
                table: "PaymentTransactions",
                column: "GATEWAYTRANSACTIONID",
                unique: true,
                filter: "\"GATEWAYTRANSACTIONID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentTransactions_GATEWAYTRANSACTIONID",
                table: "PaymentTransactions");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_GATEWAYTRANSACTIONID",
                table: "PaymentTransactions",
                column: "GATEWAYTRANSACTIONID");
        }
    }
}
