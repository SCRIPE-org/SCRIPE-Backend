using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddCrmWorkflowAndReportIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_CRM_ACT_TEN_LEAD_OCC",
                schema: "CRM",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "LEAD_ID", "OCCURRED_AT_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_ACT_TEN_OPP_OCC",
                schema: "CRM",
                table: "crm_sales_activities",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID", "OCCURRED_AT_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_OWN",
                schema: "CRM",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "PIPELINE_ID", "OWNER_USER_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_STG",
                schema: "CRM",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "PIPELINE_ID", "STAGE_KEY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_OWN_STG",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID", "STAGE_KEY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_STAT_CRT",
                schema: "CRM",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "STATUS", "CREATED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_APR_TEN_OPP_STG_DEC",
                schema: "CRM",
                table: "crm_approval_decisions",
                columns: new[]
                {
                    "TENANT_ID",
                    "OPPORTUNITY_ID",
                    "FROM_STAGE_KEY",
                    "TO_STAGE_KEY",
                    "DECIDED_AT_UTC",
                }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CRM_ACT_TEN_LEAD_OCC",
                schema: "CRM",
                table: "crm_sales_activities"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_ACT_TEN_OPP_OCC",
                schema: "CRM",
                table: "crm_sales_activities"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_OPP_TEN_PIPE_OWN",
                schema: "CRM",
                table: "crm_opportunities"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_OPP_TEN_PIPE_STG",
                schema: "CRM",
                table: "crm_opportunities"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_LEAD_TEN_OWN_STG",
                schema: "CRM",
                table: "crm_leads"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_LEAD_TEN_STAT_CRT",
                schema: "CRM",
                table: "crm_leads"
            );

            migrationBuilder.DropIndex(
                name: "IX_CRM_APR_TEN_OPP_STG_DEC",
                schema: "CRM",
                table: "crm_approval_decisions"
            );
        }
    }
}
