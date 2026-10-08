using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddResourceRentalPriceConfiguration type.
    /// </summary>
    public partial class AddResourceRentalPriceConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "price_book_id",
                table: "resource_rental_offerings",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "version",
                table: "resource_rental_offerings",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "configuration_idempotency_key",
                table: "price_book_versions",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_resource_rental_offerings_price_book_id",
                table: "resource_rental_offerings",
                column: "price_book_id");

            migrationBuilder.CreateIndex(
                name: "IX_resource_rental_offerings_tenant_id_price_book_id",
                table: "resource_rental_offerings",
                columns: new[] { "tenant_id", "price_book_id" });

            migrationBuilder.CreateIndex(
                name: "IX_price_book_versions_tenant_id_configuration_idempotency_key",
                table: "price_book_versions",
                columns: new[] { "tenant_id", "configuration_idempotency_key" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_resource_rental_offerings_price_books_price_book_id",
                table: "resource_rental_offerings",
                column: "price_book_id",
                principalTable: "price_books",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_resource_rental_offerings_price_books_price_book_id",
                table: "resource_rental_offerings");

            migrationBuilder.DropIndex(
                name: "IX_resource_rental_offerings_price_book_id",
                table: "resource_rental_offerings");

            migrationBuilder.DropIndex(
                name: "IX_resource_rental_offerings_tenant_id_price_book_id",
                table: "resource_rental_offerings");

            migrationBuilder.DropIndex(
                name: "IX_price_book_versions_tenant_id_configuration_idempotency_key",
                table: "price_book_versions");

            migrationBuilder.DropColumn(
                name: "price_book_id",
                table: "resource_rental_offerings");

            migrationBuilder.DropColumn(
                name: "version",
                table: "resource_rental_offerings");

            migrationBuilder.DropColumn(
                name: "configuration_idempotency_key",
                table: "price_book_versions");
        }
    }
}
