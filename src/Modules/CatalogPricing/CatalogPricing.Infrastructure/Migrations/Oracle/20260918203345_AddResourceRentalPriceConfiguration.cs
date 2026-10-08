using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.Oracle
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
                name: "PRICE_BOOK_ID",
                table: "RESOURCE_RENTAL_OFFERINGS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "VERSION",
                table: "RESOURCE_RENTAL_OFFERINGS",
                type: "NUMBER(19)",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "CONFIGURATION_IDEMPOTENCY_KEY",
                table: "PRICE_BOOK_VERSIONS",
                type: "VARCHAR2(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_PRICE_BOOK_ID",
                table: "RESOURCE_RENTAL_OFFERINGS",
                column: "PRICE_BOOK_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_TENANT_ID_PRICE_BOOK_ID",
                table: "RESOURCE_RENTAL_OFFERINGS",
                columns: new[] { "TENANT_ID", "PRICE_BOOK_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOK_VERSIONS_TENANT_ID_CONFIGURATION_IDEMPOTENCY_KEY",
                table: "PRICE_BOOK_VERSIONS",
                columns: new[] { "TENANT_ID", "CONFIGURATION_IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"CONFIGURATION_IDEMPOTENCY_KEY\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_RESOURCE_RENTAL_OFFERINGS_PRICE_BOOKS_PRICE_BOOK_ID",
                table: "RESOURCE_RENTAL_OFFERINGS",
                column: "PRICE_BOOK_ID",
                principalTable: "PRICE_BOOKS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RESOURCE_RENTAL_OFFERINGS_PRICE_BOOKS_PRICE_BOOK_ID",
                table: "RESOURCE_RENTAL_OFFERINGS");

            migrationBuilder.DropIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_PRICE_BOOK_ID",
                table: "RESOURCE_RENTAL_OFFERINGS");

            migrationBuilder.DropIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_TENANT_ID_PRICE_BOOK_ID",
                table: "RESOURCE_RENTAL_OFFERINGS");

            migrationBuilder.DropIndex(
                name: "IX_PRICE_BOOK_VERSIONS_TENANT_ID_CONFIGURATION_IDEMPOTENCY_KEY",
                table: "PRICE_BOOK_VERSIONS");

            migrationBuilder.DropColumn(
                name: "PRICE_BOOK_ID",
                table: "RESOURCE_RENTAL_OFFERINGS");

            migrationBuilder.DropColumn(
                name: "VERSION",
                table: "RESOURCE_RENTAL_OFFERINGS");

            migrationBuilder.DropColumn(
                name: "CONFIGURATION_IDEMPOTENCY_KEY",
                table: "PRICE_BOOK_VERSIONS");
        }
    }
}
