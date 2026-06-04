using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class RenameStripeFieldsToGatewayAgnostic : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "stripe_subscription_id",
                table: "TenantSubscriptions",
                newName: "gateway_subscription_id");

            migrationBuilder.RenameColumn(
                name: "stripe_customer_id",
                table: "TenantSubscriptions",
                newName: "gateway_customer_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_stripe_subscription_id",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_gateway_subscription_id");

            migrationBuilder.AddColumn<int>(
                name: "payment_gateway",
                table: "TenantSubscriptions",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "payment_gateway",
                table: "TenantSubscriptions");

            migrationBuilder.RenameColumn(
                name: "gateway_subscription_id",
                table: "TenantSubscriptions",
                newName: "stripe_subscription_id");

            migrationBuilder.RenameColumn(
                name: "gateway_customer_id",
                table: "TenantSubscriptions",
                newName: "stripe_customer_id");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_gateway_subscription_id",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_stripe_subscription_id");
        }
    }
}
