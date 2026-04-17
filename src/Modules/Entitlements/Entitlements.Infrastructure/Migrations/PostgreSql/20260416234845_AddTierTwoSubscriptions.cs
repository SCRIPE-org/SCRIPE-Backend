using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTierTwoSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TenantPlans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    price = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    billing_cycle = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_public = table.Column<bool>(type: "boolean", nullable: false),
                    trial_days = table.Column<int>(type: "integer", nullable: false),
                    max_users = table.Column<int>(type: "integer", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_TenantPlans", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanFeatures",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    value_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    display_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPlanFeatures", x => x.id);
                    table.ForeignKey(
                        name: "FK_TenantPlanFeatures_TenantPlans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalTable: "TenantPlans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserSubscriptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    trial_ends_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_auto_renew = table.Column<bool>(type: "boolean", nullable: false),
                    external_ref = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSubscriptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_UserSubscriptions_TenantPlans_tenant_plan_id",
                        column: x => x.tenant_plan_id,
                        principalTable: "TenantPlans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id",
                table: "TenantPlanFeatures",
                column: "tenant_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_tenant_plan_id_key",
                table: "TenantPlanFeatures",
                columns: new[] { "tenant_plan_id", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_is_active",
                table: "TenantPlans",
                column: "is_active");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_is_deleted",
                table: "TenantPlans",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_is_public",
                table: "TenantPlans",
                column: "is_public");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_tenant_id",
                table: "TenantPlans",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_tenant_id_name",
                table: "TenantPlans",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_tenant_id_sort_order",
                table: "TenantPlans",
                columns: new[] { "tenant_id", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_expires_at",
                table: "UserSubscriptions",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_is_deleted",
                table: "UserSubscriptions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_status",
                table: "UserSubscriptions",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_tenant_id",
                table: "UserSubscriptions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_tenant_plan_id",
                table: "UserSubscriptions",
                column: "tenant_plan_id");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_trial_ends_at",
                table: "UserSubscriptions",
                column: "trial_ends_at");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_user_id",
                table: "UserSubscriptions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_user_id_tenant_id_status",
                table: "UserSubscriptions",
                columns: new[] { "user_id", "tenant_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenantPlanFeatures");

            migrationBuilder.DropTable(
                name: "UserSubscriptions");

            migrationBuilder.DropTable(
                name: "TenantPlans");
        }
    }
}
