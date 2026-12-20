using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTierCRlsTenantIdColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                schema: "entitlements",
                table: "invoice_line_items",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000")
            );

            migrationBuilder.CreateIndex(
                name: "IX_inv_line_items_tenant_id",
                schema: "entitlements",
                table: "invoice_line_items",
                column: "tenant_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_inv_line_items_tenant_id",
                schema: "entitlements",
                table: "invoice_line_items"
            );

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "entitlements",
                table: "invoice_line_items"
            );
        }
    }
}
