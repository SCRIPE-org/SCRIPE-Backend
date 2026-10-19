using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "finance");

            migrationBuilder.RenameTable(
                name: "recorded_payments",
                newName: "recorded_payments",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "payment_refunds",
                newName: "payment_refunds",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "payment_receipts",
                newName: "payment_receipts",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "payment_allocations",
                newName: "payment_allocations",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "customer_invoices",
                newName: "customer_invoices",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "customer_invoice_lines",
                newName: "customer_invoice_lines",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "customer_invoice_adjustments",
                newName: "customer_invoice_adjustments",
                newSchema: "finance");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "recorded_payments",
                schema: "finance",
                newName: "recorded_payments");

            migrationBuilder.RenameTable(
                name: "payment_refunds",
                schema: "finance",
                newName: "payment_refunds");

            migrationBuilder.RenameTable(
                name: "payment_receipts",
                schema: "finance",
                newName: "payment_receipts");

            migrationBuilder.RenameTable(
                name: "payment_allocations",
                schema: "finance",
                newName: "payment_allocations");

            migrationBuilder.RenameTable(
                name: "customer_invoices",
                schema: "finance",
                newName: "customer_invoices");

            migrationBuilder.RenameTable(
                name: "customer_invoice_lines",
                schema: "finance",
                newName: "customer_invoice_lines");

            migrationBuilder.RenameTable(
                name: "customer_invoice_adjustments",
                schema: "finance",
                newName: "customer_invoice_adjustments");
        }
    }
}
