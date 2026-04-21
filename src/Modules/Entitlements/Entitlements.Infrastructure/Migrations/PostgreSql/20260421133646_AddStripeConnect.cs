using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddStripeConnect : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "connect_commission_rate",
                table: "Editions",
                type: "numeric(5,4)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TenantStripeAccounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stripe_account_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    account_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    onboarding_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    charges_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    payouts_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    onboarding_completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    disabled_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    default_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    commission_rate = table.Column<decimal>(type: "numeric(5,4)", nullable: true),
                    payout_delay_days = table.Column<int>(type: "integer", nullable: false),
                    last_payout_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    total_payouts_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    total_payouts_count = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantStripeAccounts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "PlatformCommissions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_stripe_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stripe_payment_intent_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    stripe_transfer_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    stripe_charge_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    gross_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    commission_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    commission_rate = table.Column<decimal>(type: "numeric(5,4)", nullable: false),
                    net_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    collected_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    refunded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    refunded_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformCommissions", x => x.id);
                    table.ForeignKey(
                        name: "FK_PlatformCommissions_TenantStripeAccounts_tenant_stripe_acco~",
                        column: x => x.tenant_stripe_account_id,
                        principalTable: "TenantStripeAccounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PlatformCommissions_UserSubscriptions_user_subscription_id",
                        column: x => x.user_subscription_id,
                        principalTable: "UserSubscriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_is_deleted",
                table: "PlatformCommissions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_status",
                table: "PlatformCommissions",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_stripe_payment_intent_id",
                table: "PlatformCommissions",
                column: "stripe_payment_intent_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_tenant_id",
                table: "PlatformCommissions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_tenant_id_created_at",
                table: "PlatformCommissions",
                columns: new[] { "tenant_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_tenant_stripe_account_id",
                table: "PlatformCommissions",
                column: "tenant_stripe_account_id");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_user_subscription_id",
                table: "PlatformCommissions",
                column: "user_subscription_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_is_deleted",
                table: "TenantStripeAccounts",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_onboarding_status",
                table: "TenantStripeAccounts",
                column: "onboarding_status");

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_stripe_account_id",
                table: "TenantStripeAccounts",
                column: "stripe_account_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_tenant_id",
                table: "TenantStripeAccounts",
                column: "tenant_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlatformCommissions");

            migrationBuilder.DropTable(
                name: "TenantStripeAccounts");

            migrationBuilder.DropColumn(
                name: "connect_commission_rate",
                table: "Editions");
        }
    }
}
