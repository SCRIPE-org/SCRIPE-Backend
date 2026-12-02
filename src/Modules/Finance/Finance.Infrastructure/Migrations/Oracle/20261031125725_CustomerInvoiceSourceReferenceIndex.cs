using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class CustomerInvoiceSourceReferenceIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_SOURCE_REFERENCE",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "SOURCE_REFERENCE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"SOURCE_REFERENCE\" IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_SOURCE_REFERENCE",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES"
            );
        }
    }
}
