using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "INVOICE_LINE_ITEMS",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.CreateIndex(
                name: "IX_inv_line_items_tenant_id",
                schema: "ENTITLEMENTS",
                table: "INVOICE_LINE_ITEMS",
                column: "TENANT_ID"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_inv_line_items_tenant_id",
                schema: "ENTITLEMENTS",
                table: "INVOICE_LINE_ITEMS"
            );

            migrationBuilder.DropColumn(
                name: "TENANT_ID",
                schema: "ENTITLEMENTS",
                table: "INVOICE_LINE_ITEMS"
            );
        }
    }
}
