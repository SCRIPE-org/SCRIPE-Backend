using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddGatewayCheckoutSessionId type.
    /// </summary>
    public partial class AddGatewayCheckoutSessionId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GATEWAYCHECKOUTSESSIONID",
                table: "TenantSubscriptions",
                type: "VARCHAR2(255)",
                maxLength: 255,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GATEWAYCHECKOUTSESSIONID",
                table: "TenantSubscriptions");
        }
    }
}
