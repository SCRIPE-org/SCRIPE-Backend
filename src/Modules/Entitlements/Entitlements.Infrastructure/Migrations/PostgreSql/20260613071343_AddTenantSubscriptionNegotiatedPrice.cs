using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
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
                name: "is_custom_price",
                table: "TenantSubscriptions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "negotiated_amount",
                table: "TenantSubscriptions",
                type: "numeric(18,2)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_custom_price",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "negotiated_amount",
                table: "TenantSubscriptions");
        }
    }
}
