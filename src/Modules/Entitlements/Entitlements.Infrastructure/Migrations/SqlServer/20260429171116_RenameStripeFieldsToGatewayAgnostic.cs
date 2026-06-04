using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class RenameStripeFieldsToGatewayAgnostic : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "StripeSubscriptionId",
                table: "TenantSubscriptions",
                newName: "GatewaySubscriptionId");

            migrationBuilder.RenameColumn(
                name: "StripeCustomerId",
                table: "TenantSubscriptions",
                newName: "GatewayCustomerId");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_StripeSubscriptionId",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_GatewaySubscriptionId");

            migrationBuilder.AddColumn<int>(
                name: "PaymentGateway",
                table: "TenantSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PaymentGateway",
                table: "TenantSubscriptions");

            migrationBuilder.RenameColumn(
                name: "GatewaySubscriptionId",
                table: "TenantSubscriptions",
                newName: "StripeSubscriptionId");

            migrationBuilder.RenameColumn(
                name: "GatewayCustomerId",
                table: "TenantSubscriptions",
                newName: "StripeCustomerId");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_GatewaySubscriptionId",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_StripeSubscriptionId");
        }
    }
}
