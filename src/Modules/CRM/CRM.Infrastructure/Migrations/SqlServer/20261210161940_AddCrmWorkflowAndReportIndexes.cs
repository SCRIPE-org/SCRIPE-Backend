using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.SqlServer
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
                columns: new[] { "TenantId", "LeadId", "OccurredAtUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_ACT_TEN_OPP_OCC",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TenantId", "OpportunityId", "OccurredAtUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_OWN",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "PipelineId", "OwnerUserId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_STG",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "PipelineId", "StageKey" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_OWN_STG",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "OwnerUserId", "StageKey" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_STAT_CRT",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "Status", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CRM_APR_TEN_OPP_STG_DEC",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[]
                {
                    "TenantId",
                    "OpportunityId",
                    "FromStageKey",
                    "ToStageKey",
                    "DecidedAtUtc",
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
