using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class CustomerInvoiceSourceReferenceIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_customer_invoices_tenant_id_source_reference",
                schema: "finance",
                table: "customer_invoices",
                columns: new[] { "tenant_id", "source_reference" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_customer_invoices_tenant_id_source_reference",
                schema: "finance",
                table: "customer_invoices"
            );
        }
    }
}
