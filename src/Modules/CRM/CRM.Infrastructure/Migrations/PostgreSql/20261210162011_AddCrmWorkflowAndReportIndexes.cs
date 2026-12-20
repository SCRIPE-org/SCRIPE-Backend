using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddCrmWorkflowAndReportIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_CRM_ACT_TEN_LEAD_OCC",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "lead_id", "occurred_at_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_ACT_TEN_OPP_OCC",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "tenant_id", "opportunity_id", "occurred_at_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_OWN",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "pipeline_id", "owner_user_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_STG",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "pipeline_id", "stage_key" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_OWN_STG",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "owner_user_id", "stage_key" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_STAT_CRT",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "status", "created_at" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_APR_TEN_OPP_STG_DEC",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[]
                {
                    "tenant_id",
                    "opportunity_id",
                    "from_stage_key",
                    "to_stage_key",
                    "decided_at_utc",
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CRM_ACT_TEN_LEAD_OCC",
                schema: "crm",
                table: "crm_sales_activities"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_ACT_TEN_OPP_OCC",
                schema: "crm",
                table: "crm_sales_activities"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_OPP_TEN_PIPE_OWN",
                schema: "crm",
                table: "crm_opportunities"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_OPP_TEN_PIPE_STG",
                schema: "crm",
                table: "crm_opportunities"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_LEAD_TEN_OWN_STG",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_LEAD_TEN_STAT_CRT",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_APR_TEN_OPP_STG_DEC",
                schema: "crm",
                table: "crm_approval_decisions"
            );
        }
    }
}
