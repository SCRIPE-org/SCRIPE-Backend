using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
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
                name: "IsCustomPrice",
                table: "TenantSubscriptions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "NegotiatedAmount",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsCustomPrice",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "NegotiatedAmount",
                table: "TenantSubscriptions");
        }
    }
}
