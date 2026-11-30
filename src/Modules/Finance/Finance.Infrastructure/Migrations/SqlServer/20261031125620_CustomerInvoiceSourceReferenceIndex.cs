using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class CustomerInvoiceSourceReferenceIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_CustomerInvoices_TenantId_SourceReference",
                schema: "finance",
                table: "CustomerInvoices",
                columns: new[] { "TenantId", "SourceReference" },
                unique: true,
                filter: "[TenantId] IS NOT NULL AND [SourceReference] IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerInvoices_TenantId_SourceReference",
                schema: "finance",
                table: "CustomerInvoices"
            );
        }
    }
}
