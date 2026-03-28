using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class UpdateTheMarketPlace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_login_themes_required_edition",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "required_edition",
                table: "login_themes");

            migrationBuilder.AddColumn<bool>(
                name: "is_also_buyable",
                table: "login_themes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "min_tier_level",
                table: "login_themes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "price",
                table: "login_themes",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "price_currency",
                table: "login_themes",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pricing_type",
                table: "login_themes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "login_theme_purchases",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_theme_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purchased_by_admin_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paid_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    transaction_ref = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    purchased_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_refunded = table.Column<bool>(type: "boolean", nullable: false),
                    refunded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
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
                    table.PrimaryKey("PK_login_theme_purchases", x => x.id);
                    table.ForeignKey(
                        name: "FK_login_theme_purchases_login_themes_login_theme_id",
                        column: x => x.login_theme_id,
                        principalTable: "login_themes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_min_tier_level",
                table: "login_themes",
                column: "min_tier_level");

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_pricing_type",
                table: "login_themes",
                column: "pricing_type");

            migrationBuilder.CreateIndex(
                name: "IX_login_theme_purchases_login_theme_id",
                table: "login_theme_purchases",
                column: "login_theme_id");

            migrationBuilder.CreateIndex(
                name: "IX_login_theme_purchases_tenant_id",
                table: "login_theme_purchases",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_login_theme_purchases_tenant_id_login_theme_id",
                table: "login_theme_purchases",
                columns: new[] { "tenant_id", "login_theme_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "login_theme_purchases");

            migrationBuilder.DropIndex(
                name: "IX_login_themes_min_tier_level",
                table: "login_themes");

            migrationBuilder.DropIndex(
                name: "IX_login_themes_pricing_type",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "is_also_buyable",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "min_tier_level",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "price",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "price_currency",
                table: "login_themes");

            migrationBuilder.DropColumn(
                name: "pricing_type",
                table: "login_themes");

            migrationBuilder.AddColumn<string>(
                name: "required_edition",
                table: "login_themes",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_login_themes_required_edition",
                table: "login_themes",
                column: "required_edition");
        }
    }
}
