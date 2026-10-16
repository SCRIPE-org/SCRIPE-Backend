using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddPriceQuoteOverrides type.
    /// </summary>
    public partial class AddPriceQuoteOverrides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "price_quote_overrides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    price_quote_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_grand_total = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    adjustment_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    overridden_grand_total = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    applied_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_quote_overrides", x => x.id);
                    table.ForeignKey(
                        name: "FK_price_quote_overrides_price_quotes_price_quote_id",
                        column: x => x.price_quote_id,
                        principalTable: "price_quotes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_price_quote_overrides_price_quote_id",
                table: "price_quote_overrides",
                column: "price_quote_id");

            migrationBuilder.CreateIndex(
                name: "IX_price_quote_overrides_tenant_id",
                table: "price_quote_overrides",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_price_quote_overrides_tenant_id_idempotency_key",
                table: "price_quote_overrides",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_price_quote_overrides_tenant_id_price_quote_id",
                table: "price_quote_overrides",
                columns: new[] { "tenant_id", "price_quote_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "price_quote_overrides");
        }
    }
}
