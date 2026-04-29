using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RenameStripeFieldsToGatewayAgnostic : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "STRIPESUBSCRIPTIONID",
                table: "TenantSubscriptions",
                newName: "GATEWAYSUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "STRIPECUSTOMERID",
                table: "TenantSubscriptions",
                newName: "GATEWAYCUSTOMERID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_STRIPESUBSCRIPTIONID",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_GATEWAYSUBSCRIPTIONID");

            migrationBuilder.AddColumn<int>(
                name: "PAYMENTGATEWAY",
                table: "TenantSubscriptions",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PAYMENTGATEWAY",
                table: "TenantSubscriptions");

            migrationBuilder.RenameColumn(
                name: "GATEWAYSUBSCRIPTIONID",
                table: "TenantSubscriptions",
                newName: "STRIPESUBSCRIPTIONID");

            migrationBuilder.RenameColumn(
                name: "GATEWAYCUSTOMERID",
                table: "TenantSubscriptions",
                newName: "STRIPECUSTOMERID");

            migrationBuilder.RenameIndex(
                name: "IX_TenantSubscriptions_GATEWAYSUBSCRIPTIONID",
                table: "TenantSubscriptions",
                newName: "IX_TenantSubscriptions_STRIPESUBSCRIPTIONID");
        }
    }
}
