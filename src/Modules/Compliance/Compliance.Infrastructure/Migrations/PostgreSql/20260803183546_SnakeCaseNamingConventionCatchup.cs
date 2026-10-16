using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ComplianceReports_RegulationProfiles_regulation_profile_id",
                table: "ComplianceReports");

            migrationBuilder.DropForeignKey(
                name: "FK_ConsentPurposes_RegulationProfiles_regulation_profile_id",
                table: "ConsentPurposes");

            migrationBuilder.DropForeignKey(
                name: "FK_ConsentRecords_ConsentPurposes_purpose_id",
                table: "ConsentRecords");

            migrationBuilder.DropForeignKey(
                name: "FK_ConsentSnapshots_ConsentPurposes_purpose_id",
                table: "ConsentSnapshots");

            migrationBuilder.DropForeignKey(
                name: "FK_DataSubjectRequests_RegulationProfiles_regulation_profile_id",
                table: "DataSubjectRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_DsrModuleExecutions_DataSubjectRequests_data_subject_reques~",
                table: "DsrModuleExecutions");

            migrationBuilder.DropForeignKey(
                name: "FK_DsrStatusHistories_DataSubjectRequests_data_subject_request~",
                table: "DsrStatusHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_RetentionExecutions_RetentionPolicies_retention_policy_id",
                table: "RetentionExecutions");

            migrationBuilder.DropForeignKey(
                name: "FK_RetentionPolicies_RegulationProfiles_regulation_profile_id",
                table: "RetentionPolicies");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RetentionPolicies",
                table: "RetentionPolicies");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RetentionExecutions",
                table: "RetentionExecutions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RegulationProfiles",
                table: "RegulationProfiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DsrStatusHistories",
                table: "DsrStatusHistories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DsrModuleExecutions",
                table: "DsrModuleExecutions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DataSubjectRequests",
                table: "DataSubjectRequests");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DataInventoryItems",
                table: "DataInventoryItems");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ConsentSnapshots",
                table: "ConsentSnapshots");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ConsentRecords",
                table: "ConsentRecords");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ConsentPurposes",
                table: "ConsentPurposes");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ComplianceReports",
                table: "ComplianceReports");

            migrationBuilder.RenameTable(
                name: "RetentionPolicies",
                newName: "retention_policies");

            migrationBuilder.RenameTable(
                name: "RetentionExecutions",
                newName: "retention_executions");

            migrationBuilder.RenameTable(
                name: "RegulationProfiles",
                newName: "regulation_profiles");

            migrationBuilder.RenameTable(
                name: "DsrStatusHistories",
                newName: "dsr_status_histories");

            migrationBuilder.RenameTable(
                name: "DsrModuleExecutions",
                newName: "dsr_module_executions");

            migrationBuilder.RenameTable(
                name: "DataSubjectRequests",
                newName: "data_subject_requests");

            migrationBuilder.RenameTable(
                name: "DataInventoryItems",
                newName: "data_inventory_items");

            migrationBuilder.RenameTable(
                name: "ConsentSnapshots",
                newName: "consent_snapshots");

            migrationBuilder.RenameTable(
                name: "ConsentRecords",
                newName: "consent_records");

            migrationBuilder.RenameTable(
                name: "ConsentPurposes",
                newName: "consent_purposes");

            migrationBuilder.RenameTable(
                name: "ComplianceReports",
                newName: "compliance_reports");

            migrationBuilder.RenameIndex(
                name: "IX_RetentionPolicies_tenant_id",
                table: "retention_policies",
                newName: "IX_retention_policies_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_RetentionPolicies_regulation_profile_id",
                table: "retention_policies",
                newName: "IX_retention_policies_regulation_profile_id");

            migrationBuilder.RenameIndex(
                name: "IX_RetentionExecutions_retention_policy_id",
                table: "retention_executions",
                newName: "IX_retention_executions_retention_policy_id");

            migrationBuilder.RenameIndex(
                name: "IX_RegulationProfiles_code",
                table: "regulation_profiles",
                newName: "IX_regulation_profiles_code");

            migrationBuilder.RenameIndex(
                name: "IX_DsrStatusHistories_data_subject_request_id",
                table: "dsr_status_histories",
                newName: "IX_dsr_status_histories_data_subject_request_id");

            migrationBuilder.RenameIndex(
                name: "IX_DsrModuleExecutions_data_subject_request_id_module_name",
                table: "dsr_module_executions",
                newName: "IX_dsr_module_executions_data_subject_request_id_module_name");

            migrationBuilder.RenameIndex(
                name: "IX_DataSubjectRequests_tenant_id",
                table: "data_subject_requests",
                newName: "IX_data_subject_requests_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_DataSubjectRequests_status",
                table: "data_subject_requests",
                newName: "IX_data_subject_requests_status");

            migrationBuilder.RenameIndex(
                name: "IX_DataSubjectRequests_regulation_profile_id",
                table: "data_subject_requests",
                newName: "IX_data_subject_requests_regulation_profile_id");

            migrationBuilder.RenameIndex(
                name: "IX_DataInventoryItems_tenant_id_module_name_entity_name_field_~",
                table: "data_inventory_items",
                newName: "IX_data_inventory_items_tenant_id_module_name_entity_name_fiel~");

            migrationBuilder.RenameIndex(
                name: "IX_DataInventoryItems_tenant_id",
                table: "data_inventory_items",
                newName: "IX_data_inventory_items_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_ConsentSnapshots_tenant_id_subject_id_purpose_id",
                table: "consent_snapshots",
                newName: "IX_consent_snapshots_tenant_id_subject_id_purpose_id");

            migrationBuilder.RenameIndex(
                name: "IX_ConsentSnapshots_purpose_id",
                table: "consent_snapshots",
                newName: "IX_consent_snapshots_purpose_id");

            migrationBuilder.RenameIndex(
                name: "IX_ConsentRecords_tenant_id_subject_id",
                table: "consent_records",
                newName: "IX_consent_records_tenant_id_subject_id");

            migrationBuilder.RenameIndex(
                name: "IX_ConsentRecords_purpose_id",
                table: "consent_records",
                newName: "IX_consent_records_purpose_id");

            migrationBuilder.RenameIndex(
                name: "IX_ConsentPurposes_regulation_profile_id_key",
                table: "consent_purposes",
                newName: "IX_consent_purposes_regulation_profile_id_key");

            migrationBuilder.RenameIndex(
                name: "IX_ComplianceReports_tenant_id",
                table: "compliance_reports",
                newName: "IX_compliance_reports_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_ComplianceReports_regulation_profile_id",
                table: "compliance_reports",
                newName: "IX_compliance_reports_regulation_profile_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_retention_policies",
                table: "retention_policies",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_retention_executions",
                table: "retention_executions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_regulation_profiles",
                table: "regulation_profiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_dsr_status_histories",
                table: "dsr_status_histories",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_dsr_module_executions",
                table: "dsr_module_executions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_data_subject_requests",
                table: "data_subject_requests",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_data_inventory_items",
                table: "data_inventory_items",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_consent_snapshots",
                table: "consent_snapshots",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_consent_records",
                table: "consent_records",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_consent_purposes",
                table: "consent_purposes",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_compliance_reports",
                table: "compliance_reports",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_compliance_reports_regulation_profiles_regulation_profile_id",
                table: "compliance_reports",
                column: "regulation_profile_id",
                principalTable: "regulation_profiles",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_consent_purposes_regulation_profiles_regulation_profile_id",
                table: "consent_purposes",
                column: "regulation_profile_id",
                principalTable: "regulation_profiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_consent_records_consent_purposes_purpose_id",
                table: "consent_records",
                column: "purpose_id",
                principalTable: "consent_purposes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_consent_snapshots_consent_purposes_purpose_id",
                table: "consent_snapshots",
                column: "purpose_id",
                principalTable: "consent_purposes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_data_subject_requests_regulation_profiles_regulation_profil~",
                table: "data_subject_requests",
                column: "regulation_profile_id",
                principalTable: "regulation_profiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_dsr_module_executions_data_subject_requests_data_subject_re~",
                table: "dsr_module_executions",
                column: "data_subject_request_id",
                principalTable: "data_subject_requests",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_dsr_status_histories_data_subject_requests_data_subject_req~",
                table: "dsr_status_histories",
                column: "data_subject_request_id",
                principalTable: "data_subject_requests",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_retention_executions_retention_policies_retention_policy_id",
                table: "retention_executions",
                column: "retention_policy_id",
                principalTable: "retention_policies",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_retention_policies_regulation_profiles_regulation_profile_id",
                table: "retention_policies",
                column: "regulation_profile_id",
                principalTable: "regulation_profiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_compliance_reports_regulation_profiles_regulation_profile_id",
                table: "compliance_reports");

            migrationBuilder.DropForeignKey(
                name: "FK_consent_purposes_regulation_profiles_regulation_profile_id",
                table: "consent_purposes");

            migrationBuilder.DropForeignKey(
                name: "FK_consent_records_consent_purposes_purpose_id",
                table: "consent_records");

            migrationBuilder.DropForeignKey(
                name: "FK_consent_snapshots_consent_purposes_purpose_id",
                table: "consent_snapshots");

            migrationBuilder.DropForeignKey(
                name: "FK_data_subject_requests_regulation_profiles_regulation_profil~",
                table: "data_subject_requests");

            migrationBuilder.DropForeignKey(
                name: "FK_dsr_module_executions_data_subject_requests_data_subject_re~",
                table: "dsr_module_executions");

            migrationBuilder.DropForeignKey(
                name: "FK_dsr_status_histories_data_subject_requests_data_subject_req~",
                table: "dsr_status_histories");

            migrationBuilder.DropForeignKey(
                name: "FK_retention_executions_retention_policies_retention_policy_id",
                table: "retention_executions");

            migrationBuilder.DropForeignKey(
                name: "FK_retention_policies_regulation_profiles_regulation_profile_id",
                table: "retention_policies");

            migrationBuilder.DropPrimaryKey(
                name: "PK_retention_policies",
                table: "retention_policies");

            migrationBuilder.DropPrimaryKey(
                name: "PK_retention_executions",
                table: "retention_executions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_regulation_profiles",
                table: "regulation_profiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_dsr_status_histories",
                table: "dsr_status_histories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_dsr_module_executions",
                table: "dsr_module_executions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_data_subject_requests",
                table: "data_subject_requests");

            migrationBuilder.DropPrimaryKey(
                name: "PK_data_inventory_items",
                table: "data_inventory_items");

            migrationBuilder.DropPrimaryKey(
                name: "PK_consent_snapshots",
                table: "consent_snapshots");

            migrationBuilder.DropPrimaryKey(
                name: "PK_consent_records",
                table: "consent_records");

            migrationBuilder.DropPrimaryKey(
                name: "PK_consent_purposes",
                table: "consent_purposes");

            migrationBuilder.DropPrimaryKey(
                name: "PK_compliance_reports",
                table: "compliance_reports");

            migrationBuilder.RenameTable(
                name: "retention_policies",
                newName: "RetentionPolicies");

            migrationBuilder.RenameTable(
                name: "retention_executions",
                newName: "RetentionExecutions");

            migrationBuilder.RenameTable(
                name: "regulation_profiles",
                newName: "RegulationProfiles");

            migrationBuilder.RenameTable(
                name: "dsr_status_histories",
                newName: "DsrStatusHistories");

            migrationBuilder.RenameTable(
                name: "dsr_module_executions",
                newName: "DsrModuleExecutions");

            migrationBuilder.RenameTable(
                name: "data_subject_requests",
                newName: "DataSubjectRequests");

            migrationBuilder.RenameTable(
                name: "data_inventory_items",
                newName: "DataInventoryItems");

            migrationBuilder.RenameTable(
                name: "consent_snapshots",
                newName: "ConsentSnapshots");

            migrationBuilder.RenameTable(
                name: "consent_records",
                newName: "ConsentRecords");

            migrationBuilder.RenameTable(
                name: "consent_purposes",
                newName: "ConsentPurposes");

            migrationBuilder.RenameTable(
                name: "compliance_reports",
                newName: "ComplianceReports");

            migrationBuilder.RenameIndex(
                name: "IX_retention_policies_tenant_id",
                table: "RetentionPolicies",
                newName: "IX_RetentionPolicies_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_retention_policies_regulation_profile_id",
                table: "RetentionPolicies",
                newName: "IX_RetentionPolicies_regulation_profile_id");

            migrationBuilder.RenameIndex(
                name: "IX_retention_executions_retention_policy_id",
                table: "RetentionExecutions",
                newName: "IX_RetentionExecutions_retention_policy_id");

            migrationBuilder.RenameIndex(
                name: "IX_regulation_profiles_code",
                table: "RegulationProfiles",
                newName: "IX_RegulationProfiles_code");

            migrationBuilder.RenameIndex(
                name: "IX_dsr_status_histories_data_subject_request_id",
                table: "DsrStatusHistories",
                newName: "IX_DsrStatusHistories_data_subject_request_id");

            migrationBuilder.RenameIndex(
                name: "IX_dsr_module_executions_data_subject_request_id_module_name",
                table: "DsrModuleExecutions",
                newName: "IX_DsrModuleExecutions_data_subject_request_id_module_name");

            migrationBuilder.RenameIndex(
                name: "IX_data_subject_requests_tenant_id",
                table: "DataSubjectRequests",
                newName: "IX_DataSubjectRequests_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_data_subject_requests_status",
                table: "DataSubjectRequests",
                newName: "IX_DataSubjectRequests_status");

            migrationBuilder.RenameIndex(
                name: "IX_data_subject_requests_regulation_profile_id",
                table: "DataSubjectRequests",
                newName: "IX_DataSubjectRequests_regulation_profile_id");

            migrationBuilder.RenameIndex(
                name: "IX_data_inventory_items_tenant_id_module_name_entity_name_fiel~",
                table: "DataInventoryItems",
                newName: "IX_DataInventoryItems_tenant_id_module_name_entity_name_field_~");

            migrationBuilder.RenameIndex(
                name: "IX_data_inventory_items_tenant_id",
                table: "DataInventoryItems",
                newName: "IX_DataInventoryItems_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_consent_snapshots_tenant_id_subject_id_purpose_id",
                table: "ConsentSnapshots",
                newName: "IX_ConsentSnapshots_tenant_id_subject_id_purpose_id");

            migrationBuilder.RenameIndex(
                name: "IX_consent_snapshots_purpose_id",
                table: "ConsentSnapshots",
                newName: "IX_ConsentSnapshots_purpose_id");

            migrationBuilder.RenameIndex(
                name: "IX_consent_records_tenant_id_subject_id",
                table: "ConsentRecords",
                newName: "IX_ConsentRecords_tenant_id_subject_id");

            migrationBuilder.RenameIndex(
                name: "IX_consent_records_purpose_id",
                table: "ConsentRecords",
                newName: "IX_ConsentRecords_purpose_id");

            migrationBuilder.RenameIndex(
                name: "IX_consent_purposes_regulation_profile_id_key",
                table: "ConsentPurposes",
                newName: "IX_ConsentPurposes_regulation_profile_id_key");

            migrationBuilder.RenameIndex(
                name: "IX_compliance_reports_tenant_id",
                table: "ComplianceReports",
                newName: "IX_ComplianceReports_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_compliance_reports_regulation_profile_id",
                table: "ComplianceReports",
                newName: "IX_ComplianceReports_regulation_profile_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RetentionPolicies",
                table: "RetentionPolicies",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RetentionExecutions",
                table: "RetentionExecutions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RegulationProfiles",
                table: "RegulationProfiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DsrStatusHistories",
                table: "DsrStatusHistories",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DsrModuleExecutions",
                table: "DsrModuleExecutions",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DataSubjectRequests",
                table: "DataSubjectRequests",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DataInventoryItems",
                table: "DataInventoryItems",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ConsentSnapshots",
                table: "ConsentSnapshots",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ConsentRecords",
                table: "ConsentRecords",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ConsentPurposes",
                table: "ConsentPurposes",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ComplianceReports",
                table: "ComplianceReports",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_ComplianceReports_RegulationProfiles_regulation_profile_id",
                table: "ComplianceReports",
                column: "regulation_profile_id",
                principalTable: "RegulationProfiles",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ConsentPurposes_RegulationProfiles_regulation_profile_id",
                table: "ConsentPurposes",
                column: "regulation_profile_id",
                principalTable: "RegulationProfiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ConsentRecords_ConsentPurposes_purpose_id",
                table: "ConsentRecords",
                column: "purpose_id",
                principalTable: "ConsentPurposes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ConsentSnapshots_ConsentPurposes_purpose_id",
                table: "ConsentSnapshots",
                column: "purpose_id",
                principalTable: "ConsentPurposes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DataSubjectRequests_RegulationProfiles_regulation_profile_id",
                table: "DataSubjectRequests",
                column: "regulation_profile_id",
                principalTable: "RegulationProfiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DsrModuleExecutions_DataSubjectRequests_data_subject_reques~",
                table: "DsrModuleExecutions",
                column: "data_subject_request_id",
                principalTable: "DataSubjectRequests",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DsrStatusHistories_DataSubjectRequests_data_subject_request~",
                table: "DsrStatusHistories",
                column: "data_subject_request_id",
                principalTable: "DataSubjectRequests",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RetentionExecutions_RetentionPolicies_retention_policy_id",
                table: "RetentionExecutions",
                column: "retention_policy_id",
                principalTable: "RetentionPolicies",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RetentionPolicies_RegulationProfiles_regulation_profile_id",
                table: "RetentionPolicies",
                column: "regulation_profile_id",
                principalTable: "RegulationProfiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
