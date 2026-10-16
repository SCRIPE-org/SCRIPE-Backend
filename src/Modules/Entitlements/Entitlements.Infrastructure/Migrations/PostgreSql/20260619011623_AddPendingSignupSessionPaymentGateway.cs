using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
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
                name: "payment_gateway",
                table: "PendingSignupSessions",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Stripe");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "payment_gateway",
                table: "PendingSignupSessions");
        }
    }
}
