using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTenantEditionCaching : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EDITIONENDDATE",
                schema: "CQRS",
                table: "TENANTS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EDITIONNAME",
                schema: "CQRS",
                table: "TENANTS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EDITIONENDDATE",
                schema: "CQRS",
                table: "TENANTS");

            migrationBuilder.DropColumn(
                name: "EDITIONNAME",
                schema: "CQRS",
                table: "TENANTS");
        }
    }
}
