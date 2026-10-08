using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddPendingSignupSessionPaymentGateway type.
    /// </summary>
    public partial class AddPendingSignupSessionPaymentGateway : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PAYMENTGATEWAY",
                table: "PendingSignupSessions",
                type: "VARCHAR2(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Stripe");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PAYMENTGATEWAY",
                table: "PendingSignupSessions");
        }
    }
}
