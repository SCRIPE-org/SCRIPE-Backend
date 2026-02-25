using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class UpdateSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ISSUSPENDED",
                schema: "CQRS",
                table: "TENANTS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SUSPENSIONREASON",
                schema: "CQRS",
                table: "TENANTS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ISSUSPENDED",
                schema: "CQRS",
                table: "TENANTS");

            migrationBuilder.DropColumn(
                name: "SUSPENSIONREASON",
                schema: "CQRS",
                table: "TENANTS");
        }
    }
}
