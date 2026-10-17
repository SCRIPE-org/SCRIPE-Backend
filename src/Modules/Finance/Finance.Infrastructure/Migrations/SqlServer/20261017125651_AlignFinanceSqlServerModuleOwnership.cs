using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AlignFinanceSqlServerModuleOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "finance");

            migrationBuilder.RenameTable(
                name: "RecordedPayments",
                newName: "RecordedPayments",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "PaymentRefunds",
                newName: "PaymentRefunds",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "PaymentReceipts",
                newName: "PaymentReceipts",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "PaymentAllocations",
                newName: "PaymentAllocations",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "CustomerInvoices",
                newName: "CustomerInvoices",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "CustomerInvoiceLines",
                newName: "CustomerInvoiceLines",
                newSchema: "finance");

            migrationBuilder.RenameTable(
                name: "CustomerInvoiceAdjustments",
                newName: "CustomerInvoiceAdjustments",
                newSchema: "finance");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "RecordedPayments",
                schema: "finance",
                newName: "RecordedPayments");

            migrationBuilder.RenameTable(
                name: "PaymentRefunds",
                schema: "finance",
                newName: "PaymentRefunds");

            migrationBuilder.RenameTable(
                name: "PaymentReceipts",
                schema: "finance",
                newName: "PaymentReceipts");

            migrationBuilder.RenameTable(
                name: "PaymentAllocations",
                schema: "finance",
                newName: "PaymentAllocations");

            migrationBuilder.RenameTable(
                name: "CustomerInvoices",
                schema: "finance",
                newName: "CustomerInvoices");

            migrationBuilder.RenameTable(
                name: "CustomerInvoiceLines",
                schema: "finance",
                newName: "CustomerInvoiceLines");

            migrationBuilder.RenameTable(
                name: "CustomerInvoiceAdjustments",
                schema: "finance",
                newName: "CustomerInvoiceAdjustments");
        }
    }
}
