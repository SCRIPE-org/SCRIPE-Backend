using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddTenantSubscriptionNegotiatedPrice type.
    /// </summary>
    public partial class AddTenantSubscriptionNegotiatedPrice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ISCUSTOMPRICE",
                table: "TenantSubscriptions",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "NEGOTIATEDAMOUNT",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ISCUSTOMPRICE",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "NEGOTIATEDAMOUNT",
                table: "TenantSubscriptions");
        }
    }
}
