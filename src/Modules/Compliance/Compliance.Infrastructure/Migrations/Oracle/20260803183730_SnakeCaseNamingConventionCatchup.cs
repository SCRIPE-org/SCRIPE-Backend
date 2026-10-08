using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.Oracle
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
                name: "FK_ComplianceReports_RegulationProfiles_REGULATIONPROFILEID",
                table: "ComplianceReports");

            migrationBuilder.DropForeignKey(
                name: "FK_ConsentPurposes_RegulationProfiles_REGULATIONPROFILEID",
                table: "ConsentPurposes");

            migrationBuilder.DropForeignKey(
                name: "FK_ConsentRecords_ConsentPurposes_PURPOSEID",
                table: "ConsentRecords");

            migrationBuilder.DropForeignKey(
                name: "FK_ConsentSnapshots_ConsentPurposes_PURPOSEID",
                table: "ConsentSnapshots");

            migrationBuilder.DropForeignKey(
                name: "FK_DataSubjectRequests_RegulationProfiles_REGULATIONPROFILEID",
                table: "DataSubjectRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_DsrModuleExecutions_DataSubjectRequests_DATASUBJECTREQUESTID",
                table: "DsrModuleExecutions");

            migrationBuilder.DropForeignKey(
                name: "FK_DsrStatusHistories_DataSubjectRequests_DATASUBJECTREQUESTID",
                table: "DsrStatusHistories");

            migrationBuilder.DropForeignKey(
                name: "FK_RetentionExecutions_RetentionPolicies_RETENTIONPOLICYID",
                table: "RetentionExecutions");

            migrationBuilder.DropForeignKey(
                name: "FK_RetentionPolicies_RegulationProfiles_REGULATIONPROFILEID",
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

            migrationBuilder.DropIndex(
                name: "IX_DataInventoryItems_TENANTID_MODULENAME_ENTITYNAME_FIELDNAME",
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
                newName: "RETENTION_POLICIES");

            migrationBuilder.RenameTable(
                name: "RetentionExecutions",
                newName: "RETENTION_EXECUTIONS");

            migrationBuilder.RenameTable(
                name: "RegulationProfiles",
                newName: "REGULATION_PROFILES");

            migrationBuilder.RenameTable(
                name: "DsrStatusHistories",
                newName: "DSR_STATUS_HISTORIES");

            migrationBuilder.RenameTable(
                name: "DsrModuleExecutions",
                newName: "DSR_MODULE_EXECUTIONS");

            migrationBuilder.RenameTable(
                name: "DataSubjectRequests",
                newName: "DATA_SUBJECT_REQUESTS");

            migrationBuilder.RenameTable(
                name: "DataInventoryItems",
                newName: "DATA_INVENTORY_ITEMS");

            migrationBuilder.RenameTable(
                name: "ConsentSnapshots",
                newName: "CONSENT_SNAPSHOTS");

            migrationBuilder.RenameTable(
                name: "ConsentRecords",
                newName: "CONSENT_RECORDS");

            migrationBuilder.RenameTable(
                name: "ConsentPurposes",
                newName: "CONSENT_PURPOSES");

            migrationBuilder.RenameTable(
                name: "ComplianceReports",
                newName: "COMPLIANCE_REPORTS");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "RETENTION_POLICIES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "RETENTIONDAYS",
                table: "RETENTION_POLICIES",
                newName: "RETENTION_DAYS");

            migrationBuilder.RenameColumn(
                name: "REGULATIONPROFILEID",
                table: "RETENTION_POLICIES",
                newName: "REGULATION_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "NEXTEVALUATIONAT",
                table: "RETENTION_POLICIES",
                newName: "NEXT_EVALUATION_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "RETENTION_POLICIES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "RETENTION_POLICIES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MINRETENTIONDAYS",
                table: "RETENTION_POLICIES",
                newName: "MIN_RETENTION_DAYS");

            migrationBuilder.RenameColumn(
                name: "MAXRETENTIONDAYS",
                table: "RETENTION_POLICIES",
                newName: "MAX_RETENTION_DAYS");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "RETENTION_POLICIES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "RETENTION_POLICIES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRYACTION",
                table: "RETENTION_POLICIES",
                newName: "EXPIRY_ACTION");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "RETENTION_POLICIES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "RETENTION_POLICIES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "RETENTION_POLICIES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "RETENTION_POLICIES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_RetentionPolicies_TENANTID",
                table: "RETENTION_POLICIES",
                newName: "IX_RETENTION_POLICIES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_RetentionPolicies_REGULATIONPROFILEID",
                table: "RETENTION_POLICIES",
                newName: "IX_RETENTION_POLICIES_REGULATION_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "STARTEDAT",
                table: "RETENTION_EXECUTIONS",
                newName: "STARTED_AT");

            migrationBuilder.RenameColumn(
                name: "RETENTIONPOLICYID",
                table: "RETENTION_EXECUTIONS",
                newName: "RETENTION_POLICY_ID");

            migrationBuilder.RenameColumn(
                name: "RECORDSPROCESSED",
                table: "RETENTION_EXECUTIONS",
                newName: "RECORDS_PROCESSED");

            migrationBuilder.RenameColumn(
                name: "RECORDSDELETED",
                table: "RETENTION_EXECUTIONS",
                newName: "RECORDS_DELETED");

            migrationBuilder.RenameColumn(
                name: "RECORDSANONYMIZED",
                table: "RETENTION_EXECUTIONS",
                newName: "RECORDS_ANONYMIZED");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "RETENTION_EXECUTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "RETENTION_EXECUTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSUCCESSFUL",
                table: "RETENTION_EXECUTIONS",
                newName: "IS_SUCCESSFUL");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "RETENTION_EXECUTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "RETENTION_EXECUTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ERRORMESSAGE",
                table: "RETENTION_EXECUTIONS",
                newName: "ERROR_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "RETENTION_EXECUTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "RETENTION_EXECUTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "RETENTION_EXECUTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "RETENTION_EXECUTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COMPLETEDAT",
                table: "RETENTION_EXECUTIONS",
                newName: "COMPLETED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_RetentionExecutions_RETENTIONPOLICYID",
                table: "RETENTION_EXECUTIONS",
                newName: "IX_RETENTION_EXECUTIONS_RETENTION_POLICY_ID");

            migrationBuilder.RenameColumn(
                name: "REFERENCEURL",
                table: "REGULATION_PROFILES",
                newName: "REFERENCE_URL");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "REGULATION_PROFILES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "REGULATION_PROFILES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "REGULATION_PROFILES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "REGULATION_PROFILES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DSRDEADLINEDAYS",
                table: "REGULATION_PROFILES",
                newName: "DSR_DEADLINE_DAYS");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "REGULATION_PROFILES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "REGULATION_PROFILES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DEFAULTRETENTIONJSON",
                table: "REGULATION_PROFILES",
                newName: "DEFAULT_RETENTION_JSON");

            migrationBuilder.RenameColumn(
                name: "CURRENTCONSENTVERSION",
                table: "REGULATION_PROFILES",
                newName: "CURRENT_CONSENT_VERSION");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "REGULATION_PROFILES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "REGULATION_PROFILES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_RegulationProfiles_CODE",
                table: "REGULATION_PROFILES",
                newName: "IX_REGULATION_PROFILES_CODE");

            migrationBuilder.RenameColumn(
                name: "TOSTATUS",
                table: "DSR_STATUS_HISTORIES",
                newName: "TO_STATUS");

            migrationBuilder.RenameColumn(
                name: "OCCURREDAT",
                table: "DSR_STATUS_HISTORIES",
                newName: "OCCURRED_AT");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "DSR_STATUS_HISTORIES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "DSR_STATUS_HISTORIES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "DSR_STATUS_HISTORIES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "DSR_STATUS_HISTORIES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FROMSTATUS",
                table: "DSR_STATUS_HISTORIES",
                newName: "FROM_STATUS");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "DSR_STATUS_HISTORIES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "DSR_STATUS_HISTORIES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DATASUBJECTREQUESTID",
                table: "DSR_STATUS_HISTORIES",
                newName: "DATA_SUBJECT_REQUEST_ID");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "DSR_STATUS_HISTORIES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "DSR_STATUS_HISTORIES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CHANGEDBYADMINID",
                table: "DSR_STATUS_HISTORIES",
                newName: "CHANGED_BY_ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_DsrStatusHistories_DATASUBJECTREQUESTID",
                table: "DSR_STATUS_HISTORIES",
                newName: "IX_DSR_STATUS_HISTORIES_DATA_SUBJECT_REQUEST_ID");

            migrationBuilder.RenameColumn(
                name: "STARTEDAT",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "STARTED_AT");

            migrationBuilder.RenameColumn(
                name: "RETRYCOUNT",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "RETRY_COUNT");

            migrationBuilder.RenameColumn(
                name: "PROCESSEDCOUNT",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "PROCESSED_COUNT");

            migrationBuilder.RenameColumn(
                name: "MODULENAME",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "MODULE_NAME");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISCOMPLETED",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "IS_COMPLETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ERRORMESSAGE",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "ERROR_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DATASUBJECTREQUESTID",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "DATA_SUBJECT_REQUEST_ID");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COMPLETEDAT",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "COMPLETED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_DsrModuleExecutions_DATASUBJECTREQUESTID_MODULENAME",
                table: "DSR_MODULE_EXECUTIONS",
                newName: "IX_DSR_MODULE_EXECUTIONS_DATA_SUBJECT_REQUEST_ID_MODULE_NAME");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUBJECTTYPE",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "SUBJECT_TYPE");

            migrationBuilder.RenameColumn(
                name: "SUBJECTID",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "SUBJECT_ID");

            migrationBuilder.RenameColumn(
                name: "SUBJECTEMAIL",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "SUBJECT_EMAIL");

            migrationBuilder.RenameColumn(
                name: "REQUESTTYPE",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "REQUEST_TYPE");

            migrationBuilder.RenameColumn(
                name: "REQUESTERNOTES",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "REQUESTER_NOTES");

            migrationBuilder.RenameColumn(
                name: "REGULATIONPROFILEID",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "REGULATION_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPORTGENERATEDAT",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "EXPORT_GENERATED_AT");

            migrationBuilder.RenameColumn(
                name: "EXPORTFILEURL",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "EXPORT_FILE_URL");

            migrationBuilder.RenameColumn(
                name: "ERASUREEXECUTEAFTER",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "ERASURE_EXECUTE_AFTER");

            migrationBuilder.RenameColumn(
                name: "ERASURECONFIRMED",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "ERASURE_CONFIRMED");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COMPLETEDAT",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "COMPLETED_AT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNEDTOADMINID",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "ASSIGNED_TO_ADMIN_ID");

            migrationBuilder.RenameIndex(
                name: "IX_DataSubjectRequests_TENANTID",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "IX_DATA_SUBJECT_REQUESTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_DataSubjectRequests_STATUS",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "IX_DATA_SUBJECT_REQUESTS_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_DataSubjectRequests_REGULATIONPROFILEID",
                table: "DATA_SUBJECT_REQUESTS",
                newName: "IX_DATA_SUBJECT_REQUESTS_REGULATION_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "DATA_INVENTORY_ITEMS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODULENAME",
                table: "DATA_INVENTORY_ITEMS",
                newName: "MODULE_NAME");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "DATA_INVENTORY_ITEMS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "DATA_INVENTORY_ITEMS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LEGALBASIS",
                table: "DATA_INVENTORY_ITEMS",
                newName: "LEGAL_BASIS");

            migrationBuilder.RenameColumn(
                name: "ISINCLUDEDINEXPORT",
                table: "DATA_INVENTORY_ITEMS",
                newName: "IS_INCLUDED_IN_EXPORT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "DATA_INVENTORY_ITEMS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISANONYMIZEDONERASURE",
                table: "DATA_INVENTORY_ITEMS",
                newName: "IS_ANONYMIZED_ON_ERASURE");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "DATA_INVENTORY_ITEMS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FIELDNAME",
                table: "DATA_INVENTORY_ITEMS",
                newName: "FIELD_NAME");

            migrationBuilder.RenameColumn(
                name: "ENTITYNAME",
                table: "DATA_INVENTORY_ITEMS",
                newName: "ENTITY_NAME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "DATA_INVENTORY_ITEMS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "DATA_INVENTORY_ITEMS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DATACATEGORY",
                table: "DATA_INVENTORY_ITEMS",
                newName: "DATA_CATEGORY");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "DATA_INVENTORY_ITEMS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "DATA_INVENTORY_ITEMS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_DataInventoryItems_TENANTID",
                table: "DATA_INVENTORY_ITEMS",
                newName: "IX_DATA_INVENTORY_ITEMS_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "CONSENT_SNAPSHOTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUBJECTTYPE",
                table: "CONSENT_SNAPSHOTS",
                newName: "SUBJECT_TYPE");

            migrationBuilder.RenameColumn(
                name: "SUBJECTID",
                table: "CONSENT_SNAPSHOTS",
                newName: "SUBJECT_ID");

            migrationBuilder.RenameColumn(
                name: "REQUIRESRECONSENT",
                table: "CONSENT_SNAPSHOTS",
                newName: "REQUIRES_RE_CONSENT");

            migrationBuilder.RenameColumn(
                name: "PURPOSEID",
                table: "CONSENT_SNAPSHOTS",
                newName: "PURPOSE_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "CONSENT_SNAPSHOTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "CONSENT_SNAPSHOTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTUPDATEDAT",
                table: "CONSENT_SNAPSHOTS",
                newName: "LAST_UPDATED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "CONSENT_SNAPSHOTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "CONSENT_SNAPSHOTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "CONSENT_SNAPSHOTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "CONSENT_SNAPSHOTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CURRENTACTION",
                table: "CONSENT_SNAPSHOTS",
                newName: "CURRENT_ACTION");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "CONSENT_SNAPSHOTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "CONSENT_SNAPSHOTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONSENTVERSION",
                table: "CONSENT_SNAPSHOTS",
                newName: "CONSENT_VERSION");

            migrationBuilder.RenameIndex(
                name: "IX_ConsentSnapshots_TENANTID_SUBJECTID_PURPOSEID",
                table: "CONSENT_SNAPSHOTS",
                newName: "IX_CONSENT_SNAPSHOTS_TENANT_ID_SUBJECT_ID_PURPOSE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ConsentSnapshots_PURPOSEID",
                table: "CONSENT_SNAPSHOTS",
                newName: "IX_CONSENT_SNAPSHOTS_PURPOSE_ID");

            migrationBuilder.RenameColumn(
                name: "USERAGENT",
                table: "CONSENT_RECORDS",
                newName: "USER_AGENT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "CONSENT_RECORDS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SUBJECTTYPE",
                table: "CONSENT_RECORDS",
                newName: "SUBJECT_TYPE");

            migrationBuilder.RenameColumn(
                name: "SUBJECTID",
                table: "CONSENT_RECORDS",
                newName: "SUBJECT_ID");

            migrationBuilder.RenameColumn(
                name: "REGULATIONBASIS",
                table: "CONSENT_RECORDS",
                newName: "REGULATION_BASIS");

            migrationBuilder.RenameColumn(
                name: "RECORDEDAT",
                table: "CONSENT_RECORDS",
                newName: "RECORDED_AT");

            migrationBuilder.RenameColumn(
                name: "PURPOSEID",
                table: "CONSENT_RECORDS",
                newName: "PURPOSE_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "CONSENT_RECORDS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "CONSENT_RECORDS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "CONSENT_RECORDS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "CONSENT_RECORDS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IPADDRESS",
                table: "CONSENT_RECORDS",
                newName: "IP_ADDRESS");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "CONSENT_RECORDS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "CONSENT_RECORDS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "CONSENT_RECORDS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "CONSENT_RECORDS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "CONSENTVERSION",
                table: "CONSENT_RECORDS",
                newName: "CONSENT_VERSION");

            migrationBuilder.RenameColumn(
                name: "COLLECTIONMETHOD",
                table: "CONSENT_RECORDS",
                newName: "COLLECTION_METHOD");

            migrationBuilder.RenameIndex(
                name: "IX_ConsentRecords_TENANTID_SUBJECTID",
                table: "CONSENT_RECORDS",
                newName: "IX_CONSENT_RECORDS_TENANT_ID_SUBJECT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ConsentRecords_PURPOSEID",
                table: "CONSENT_RECORDS",
                newName: "IX_CONSENT_RECORDS_PURPOSE_ID");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "CONSENT_PURPOSES",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "REGULATIONPROFILEID",
                table: "CONSENT_PURPOSES",
                newName: "REGULATION_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "NAMEAR",
                table: "CONSENT_PURPOSES",
                newName: "NAME_AR");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "CONSENT_PURPOSES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "CONSENT_PURPOSES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LEGALBASIS",
                table: "CONSENT_PURPOSES",
                newName: "LEGAL_BASIS");

            migrationBuilder.RenameColumn(
                name: "ISREQUIRED",
                table: "CONSENT_PURPOSES",
                newName: "IS_REQUIRED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "CONSENT_PURPOSES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "CONSENT_PURPOSES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTIONAR",
                table: "CONSENT_PURPOSES",
                newName: "DESCRIPTION_AR");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "CONSENT_PURPOSES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "CONSENT_PURPOSES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "CONSENT_PURPOSES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "CONSENT_PURPOSES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_ConsentPurposes_REGULATIONPROFILEID_KEY",
                table: "CONSENT_PURPOSES",
                newName: "IX_CONSENT_PURPOSES_REGULATION_PROFILE_ID_KEY");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "COMPLIANCE_REPORTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "REPORTTYPE",
                table: "COMPLIANCE_REPORTS",
                newName: "REPORT_TYPE");

            migrationBuilder.RenameColumn(
                name: "REGULATIONPROFILEID",
                table: "COMPLIANCE_REPORTS",
                newName: "REGULATION_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "PERIODSTART",
                table: "COMPLIANCE_REPORTS",
                newName: "PERIOD_START");

            migrationBuilder.RenameColumn(
                name: "PERIODEND",
                table: "COMPLIANCE_REPORTS",
                newName: "PERIOD_END");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "COMPLIANCE_REPORTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "COMPLIANCE_REPORTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISREADY",
                table: "COMPLIANCE_REPORTS",
                newName: "IS_READY");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "COMPLIANCE_REPORTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "COMPLIANCE_REPORTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "GENERATEDAT",
                table: "COMPLIANCE_REPORTS",
                newName: "GENERATED_AT");

            migrationBuilder.RenameColumn(
                name: "FILEURL",
                table: "COMPLIANCE_REPORTS",
                newName: "FILE_URL");

            migrationBuilder.RenameColumn(
                name: "FILESIZEBYTES",
                table: "COMPLIANCE_REPORTS",
                newName: "FILE_SIZE_BYTES");

            migrationBuilder.RenameColumn(
                name: "ERRORMESSAGE",
                table: "COMPLIANCE_REPORTS",
                newName: "ERROR_MESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "COMPLIANCE_REPORTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "COMPLIANCE_REPORTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "COMPLIANCE_REPORTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "COMPLIANCE_REPORTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_ComplianceReports_TENANTID",
                table: "COMPLIANCE_REPORTS",
                newName: "IX_COMPLIANCE_REPORTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ComplianceReports_REGULATIONPROFILEID",
                table: "COMPLIANCE_REPORTS",
                newName: "IX_COMPLIANCE_REPORTS_REGULATION_PROFILE_ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RETENTION_POLICIES",
                table: "RETENTION_POLICIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RETENTION_EXECUTIONS",
                table: "RETENTION_EXECUTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_REGULATION_PROFILES",
                table: "REGULATION_PROFILES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DSR_STATUS_HISTORIES",
                table: "DSR_STATUS_HISTORIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DSR_MODULE_EXECUTIONS",
                table: "DSR_MODULE_EXECUTIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DATA_SUBJECT_REQUESTS",
                table: "DATA_SUBJECT_REQUESTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DATA_INVENTORY_ITEMS",
                table: "DATA_INVENTORY_ITEMS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CONSENT_SNAPSHOTS",
                table: "CONSENT_SNAPSHOTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CONSENT_RECORDS",
                table: "CONSENT_RECORDS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CONSENT_PURPOSES",
                table: "CONSENT_PURPOSES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_COMPLIANCE_REPORTS",
                table: "COMPLIANCE_REPORTS",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_DATA_INVENTORY_ITEMS_TENANT_ID_MODULE_NAME_ENTITY_NAME_FIELD_NAME",
                table: "DATA_INVENTORY_ITEMS",
                columns: new[] { "TENANT_ID", "MODULE_NAME", "ENTITY_NAME", "FIELD_NAME" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_COMPLIANCE_REPORTS_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                table: "COMPLIANCE_REPORTS",
                column: "REGULATION_PROFILE_ID",
                principalTable: "REGULATION_PROFILES",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_CONSENT_PURPOSES_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                table: "CONSENT_PURPOSES",
                column: "REGULATION_PROFILE_ID",
                principalTable: "REGULATION_PROFILES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_CONSENT_RECORDS_CONSENT_PURPOSES_PURPOSE_ID",
                table: "CONSENT_RECORDS",
                column: "PURPOSE_ID",
                principalTable: "CONSENT_PURPOSES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CONSENT_SNAPSHOTS_CONSENT_PURPOSES_PURPOSE_ID",
                table: "CONSENT_SNAPSHOTS",
                column: "PURPOSE_ID",
                principalTable: "CONSENT_PURPOSES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DATA_SUBJECT_REQUESTS_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                table: "DATA_SUBJECT_REQUESTS",
                column: "REGULATION_PROFILE_ID",
                principalTable: "REGULATION_PROFILES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DSR_MODULE_EXECUTIONS_DATA_SUBJECT_REQUESTS_DATA_SUBJECT_REQUEST_ID",
                table: "DSR_MODULE_EXECUTIONS",
                column: "DATA_SUBJECT_REQUEST_ID",
                principalTable: "DATA_SUBJECT_REQUESTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DSR_STATUS_HISTORIES_DATA_SUBJECT_REQUESTS_DATA_SUBJECT_REQUEST_ID",
                table: "DSR_STATUS_HISTORIES",
                column: "DATA_SUBJECT_REQUEST_ID",
                principalTable: "DATA_SUBJECT_REQUESTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RETENTION_EXECUTIONS_RETENTION_POLICIES_RETENTION_POLICY_ID",
                table: "RETENTION_EXECUTIONS",
                column: "RETENTION_POLICY_ID",
                principalTable: "RETENTION_POLICIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RETENTION_POLICIES_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                table: "RETENTION_POLICIES",
                column: "REGULATION_PROFILE_ID",
                principalTable: "REGULATION_PROFILES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_COMPLIANCE_REPORTS_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                table: "COMPLIANCE_REPORTS");

            migrationBuilder.DropForeignKey(
                name: "FK_CONSENT_PURPOSES_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                table: "CONSENT_PURPOSES");

            migrationBuilder.DropForeignKey(
                name: "FK_CONSENT_RECORDS_CONSENT_PURPOSES_PURPOSE_ID",
                table: "CONSENT_RECORDS");

            migrationBuilder.DropForeignKey(
                name: "FK_CONSENT_SNAPSHOTS_CONSENT_PURPOSES_PURPOSE_ID",
                table: "CONSENT_SNAPSHOTS");

            migrationBuilder.DropForeignKey(
                name: "FK_DATA_SUBJECT_REQUESTS_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                table: "DATA_SUBJECT_REQUESTS");

            migrationBuilder.DropForeignKey(
                name: "FK_DSR_MODULE_EXECUTIONS_DATA_SUBJECT_REQUESTS_DATA_SUBJECT_REQUEST_ID",
                table: "DSR_MODULE_EXECUTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_DSR_STATUS_HISTORIES_DATA_SUBJECT_REQUESTS_DATA_SUBJECT_REQUEST_ID",
                table: "DSR_STATUS_HISTORIES");

            migrationBuilder.DropForeignKey(
                name: "FK_RETENTION_EXECUTIONS_RETENTION_POLICIES_RETENTION_POLICY_ID",
                table: "RETENTION_EXECUTIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_RETENTION_POLICIES_REGULATION_PROFILES_REGULATION_PROFILE_ID",
                table: "RETENTION_POLICIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RETENTION_POLICIES",
                table: "RETENTION_POLICIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_RETENTION_EXECUTIONS",
                table: "RETENTION_EXECUTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_REGULATION_PROFILES",
                table: "REGULATION_PROFILES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DSR_STATUS_HISTORIES",
                table: "DSR_STATUS_HISTORIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DSR_MODULE_EXECUTIONS",
                table: "DSR_MODULE_EXECUTIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DATA_SUBJECT_REQUESTS",
                table: "DATA_SUBJECT_REQUESTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DATA_INVENTORY_ITEMS",
                table: "DATA_INVENTORY_ITEMS");

            migrationBuilder.DropIndex(
                name: "IX_DATA_INVENTORY_ITEMS_TENANT_ID_MODULE_NAME_ENTITY_NAME_FIELD_NAME",
                table: "DATA_INVENTORY_ITEMS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CONSENT_SNAPSHOTS",
                table: "CONSENT_SNAPSHOTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CONSENT_RECORDS",
                table: "CONSENT_RECORDS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CONSENT_PURPOSES",
                table: "CONSENT_PURPOSES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_COMPLIANCE_REPORTS",
                table: "COMPLIANCE_REPORTS");

            migrationBuilder.RenameTable(
                name: "RETENTION_POLICIES",
                newName: "RetentionPolicies");

            migrationBuilder.RenameTable(
                name: "RETENTION_EXECUTIONS",
                newName: "RetentionExecutions");

            migrationBuilder.RenameTable(
                name: "REGULATION_PROFILES",
                newName: "RegulationProfiles");

            migrationBuilder.RenameTable(
                name: "DSR_STATUS_HISTORIES",
                newName: "DsrStatusHistories");

            migrationBuilder.RenameTable(
                name: "DSR_MODULE_EXECUTIONS",
                newName: "DsrModuleExecutions");

            migrationBuilder.RenameTable(
                name: "DATA_SUBJECT_REQUESTS",
                newName: "DataSubjectRequests");

            migrationBuilder.RenameTable(
                name: "DATA_INVENTORY_ITEMS",
                newName: "DataInventoryItems");

            migrationBuilder.RenameTable(
                name: "CONSENT_SNAPSHOTS",
                newName: "ConsentSnapshots");

            migrationBuilder.RenameTable(
                name: "CONSENT_RECORDS",
                newName: "ConsentRecords");

            migrationBuilder.RenameTable(
                name: "CONSENT_PURPOSES",
                newName: "ConsentPurposes");

            migrationBuilder.RenameTable(
                name: "COMPLIANCE_REPORTS",
                newName: "ComplianceReports");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "RetentionPolicies",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "RETENTION_DAYS",
                table: "RetentionPolicies",
                newName: "RETENTIONDAYS");

            migrationBuilder.RenameColumn(
                name: "REGULATION_PROFILE_ID",
                table: "RetentionPolicies",
                newName: "REGULATIONPROFILEID");

            migrationBuilder.RenameColumn(
                name: "NEXT_EVALUATION_AT",
                table: "RetentionPolicies",
                newName: "NEXTEVALUATIONAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "RetentionPolicies",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "RetentionPolicies",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MIN_RETENTION_DAYS",
                table: "RetentionPolicies",
                newName: "MINRETENTIONDAYS");

            migrationBuilder.RenameColumn(
                name: "MAX_RETENTION_DAYS",
                table: "RetentionPolicies",
                newName: "MAXRETENTIONDAYS");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "RetentionPolicies",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "RetentionPolicies",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRY_ACTION",
                table: "RetentionPolicies",
                newName: "EXPIRYACTION");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "RetentionPolicies",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "RetentionPolicies",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "RetentionPolicies",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "RetentionPolicies",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_RETENTION_POLICIES_TENANT_ID",
                table: "RetentionPolicies",
                newName: "IX_RetentionPolicies_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_RETENTION_POLICIES_REGULATION_PROFILE_ID",
                table: "RetentionPolicies",
                newName: "IX_RetentionPolicies_REGULATIONPROFILEID");

            migrationBuilder.RenameColumn(
                name: "STARTED_AT",
                table: "RetentionExecutions",
                newName: "STARTEDAT");

            migrationBuilder.RenameColumn(
                name: "RETENTION_POLICY_ID",
                table: "RetentionExecutions",
                newName: "RETENTIONPOLICYID");

            migrationBuilder.RenameColumn(
                name: "RECORDS_PROCESSED",
                table: "RetentionExecutions",
                newName: "RECORDSPROCESSED");

            migrationBuilder.RenameColumn(
                name: "RECORDS_DELETED",
                table: "RetentionExecutions",
                newName: "RECORDSDELETED");

            migrationBuilder.RenameColumn(
                name: "RECORDS_ANONYMIZED",
                table: "RetentionExecutions",
                newName: "RECORDSANONYMIZED");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "RetentionExecutions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "RetentionExecutions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_SUCCESSFUL",
                table: "RetentionExecutions",
                newName: "ISSUCCESSFUL");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "RetentionExecutions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "RetentionExecutions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ERROR_MESSAGE",
                table: "RetentionExecutions",
                newName: "ERRORMESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "RetentionExecutions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "RetentionExecutions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "RetentionExecutions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "RetentionExecutions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COMPLETED_AT",
                table: "RetentionExecutions",
                newName: "COMPLETEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_RETENTION_EXECUTIONS_RETENTION_POLICY_ID",
                table: "RetentionExecutions",
                newName: "IX_RetentionExecutions_RETENTIONPOLICYID");

            migrationBuilder.RenameColumn(
                name: "REFERENCE_URL",
                table: "RegulationProfiles",
                newName: "REFERENCEURL");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "RegulationProfiles",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "RegulationProfiles",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "RegulationProfiles",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "RegulationProfiles",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DSR_DEADLINE_DAYS",
                table: "RegulationProfiles",
                newName: "DSRDEADLINEDAYS");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "RegulationProfiles",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "RegulationProfiles",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_RETENTION_JSON",
                table: "RegulationProfiles",
                newName: "DEFAULTRETENTIONJSON");

            migrationBuilder.RenameColumn(
                name: "CURRENT_CONSENT_VERSION",
                table: "RegulationProfiles",
                newName: "CURRENTCONSENTVERSION");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "RegulationProfiles",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "RegulationProfiles",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_REGULATION_PROFILES_CODE",
                table: "RegulationProfiles",
                newName: "IX_RegulationProfiles_CODE");

            migrationBuilder.RenameColumn(
                name: "TO_STATUS",
                table: "DsrStatusHistories",
                newName: "TOSTATUS");

            migrationBuilder.RenameColumn(
                name: "OCCURRED_AT",
                table: "DsrStatusHistories",
                newName: "OCCURREDAT");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "DsrStatusHistories",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "DsrStatusHistories",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "DsrStatusHistories",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "DsrStatusHistories",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FROM_STATUS",
                table: "DsrStatusHistories",
                newName: "FROMSTATUS");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "DsrStatusHistories",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "DsrStatusHistories",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DATA_SUBJECT_REQUEST_ID",
                table: "DsrStatusHistories",
                newName: "DATASUBJECTREQUESTID");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "DsrStatusHistories",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "DsrStatusHistories",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CHANGED_BY_ADMIN_ID",
                table: "DsrStatusHistories",
                newName: "CHANGEDBYADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_DSR_STATUS_HISTORIES_DATA_SUBJECT_REQUEST_ID",
                table: "DsrStatusHistories",
                newName: "IX_DsrStatusHistories_DATASUBJECTREQUESTID");

            migrationBuilder.RenameColumn(
                name: "STARTED_AT",
                table: "DsrModuleExecutions",
                newName: "STARTEDAT");

            migrationBuilder.RenameColumn(
                name: "RETRY_COUNT",
                table: "DsrModuleExecutions",
                newName: "RETRYCOUNT");

            migrationBuilder.RenameColumn(
                name: "PROCESSED_COUNT",
                table: "DsrModuleExecutions",
                newName: "PROCESSEDCOUNT");

            migrationBuilder.RenameColumn(
                name: "MODULE_NAME",
                table: "DsrModuleExecutions",
                newName: "MODULENAME");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "DsrModuleExecutions",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "DsrModuleExecutions",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "DsrModuleExecutions",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_COMPLETED",
                table: "DsrModuleExecutions",
                newName: "ISCOMPLETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "DsrModuleExecutions",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ERROR_MESSAGE",
                table: "DsrModuleExecutions",
                newName: "ERRORMESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "DsrModuleExecutions",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "DsrModuleExecutions",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DATA_SUBJECT_REQUEST_ID",
                table: "DsrModuleExecutions",
                newName: "DATASUBJECTREQUESTID");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "DsrModuleExecutions",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "DsrModuleExecutions",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COMPLETED_AT",
                table: "DsrModuleExecutions",
                newName: "COMPLETEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_DSR_MODULE_EXECUTIONS_DATA_SUBJECT_REQUEST_ID_MODULE_NAME",
                table: "DsrModuleExecutions",
                newName: "IX_DsrModuleExecutions_DATASUBJECTREQUESTID_MODULENAME");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "DataSubjectRequests",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUBJECT_TYPE",
                table: "DataSubjectRequests",
                newName: "SUBJECTTYPE");

            migrationBuilder.RenameColumn(
                name: "SUBJECT_ID",
                table: "DataSubjectRequests",
                newName: "SUBJECTID");

            migrationBuilder.RenameColumn(
                name: "SUBJECT_EMAIL",
                table: "DataSubjectRequests",
                newName: "SUBJECTEMAIL");

            migrationBuilder.RenameColumn(
                name: "REQUEST_TYPE",
                table: "DataSubjectRequests",
                newName: "REQUESTTYPE");

            migrationBuilder.RenameColumn(
                name: "REQUESTER_NOTES",
                table: "DataSubjectRequests",
                newName: "REQUESTERNOTES");

            migrationBuilder.RenameColumn(
                name: "REGULATION_PROFILE_ID",
                table: "DataSubjectRequests",
                newName: "REGULATIONPROFILEID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "DataSubjectRequests",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "DataSubjectRequests",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "DataSubjectRequests",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "DataSubjectRequests",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPORT_GENERATED_AT",
                table: "DataSubjectRequests",
                newName: "EXPORTGENERATEDAT");

            migrationBuilder.RenameColumn(
                name: "EXPORT_FILE_URL",
                table: "DataSubjectRequests",
                newName: "EXPORTFILEURL");

            migrationBuilder.RenameColumn(
                name: "ERASURE_EXECUTE_AFTER",
                table: "DataSubjectRequests",
                newName: "ERASUREEXECUTEAFTER");

            migrationBuilder.RenameColumn(
                name: "ERASURE_CONFIRMED",
                table: "DataSubjectRequests",
                newName: "ERASURECONFIRMED");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "DataSubjectRequests",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "DataSubjectRequests",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "DataSubjectRequests",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "DataSubjectRequests",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COMPLETED_AT",
                table: "DataSubjectRequests",
                newName: "COMPLETEDAT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNED_TO_ADMIN_ID",
                table: "DataSubjectRequests",
                newName: "ASSIGNEDTOADMINID");

            migrationBuilder.RenameIndex(
                name: "IX_DATA_SUBJECT_REQUESTS_TENANT_ID",
                table: "DataSubjectRequests",
                newName: "IX_DataSubjectRequests_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_DATA_SUBJECT_REQUESTS_STATUS",
                table: "DataSubjectRequests",
                newName: "IX_DataSubjectRequests_STATUS");

            migrationBuilder.RenameIndex(
                name: "IX_DATA_SUBJECT_REQUESTS_REGULATION_PROFILE_ID",
                table: "DataSubjectRequests",
                newName: "IX_DataSubjectRequests_REGULATIONPROFILEID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "DataInventoryItems",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODULE_NAME",
                table: "DataInventoryItems",
                newName: "MODULENAME");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "DataInventoryItems",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "DataInventoryItems",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LEGAL_BASIS",
                table: "DataInventoryItems",
                newName: "LEGALBASIS");

            migrationBuilder.RenameColumn(
                name: "IS_INCLUDED_IN_EXPORT",
                table: "DataInventoryItems",
                newName: "ISINCLUDEDINEXPORT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "DataInventoryItems",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ANONYMIZED_ON_ERASURE",
                table: "DataInventoryItems",
                newName: "ISANONYMIZEDONERASURE");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "DataInventoryItems",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FIELD_NAME",
                table: "DataInventoryItems",
                newName: "FIELDNAME");

            migrationBuilder.RenameColumn(
                name: "ENTITY_NAME",
                table: "DataInventoryItems",
                newName: "ENTITYNAME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "DataInventoryItems",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "DataInventoryItems",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DATA_CATEGORY",
                table: "DataInventoryItems",
                newName: "DATACATEGORY");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "DataInventoryItems",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "DataInventoryItems",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_DATA_INVENTORY_ITEMS_TENANT_ID",
                table: "DataInventoryItems",
                newName: "IX_DataInventoryItems_TENANTID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "ConsentSnapshots",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUBJECT_TYPE",
                table: "ConsentSnapshots",
                newName: "SUBJECTTYPE");

            migrationBuilder.RenameColumn(
                name: "SUBJECT_ID",
                table: "ConsentSnapshots",
                newName: "SUBJECTID");

            migrationBuilder.RenameColumn(
                name: "REQUIRES_RE_CONSENT",
                table: "ConsentSnapshots",
                newName: "REQUIRESRECONSENT");

            migrationBuilder.RenameColumn(
                name: "PURPOSE_ID",
                table: "ConsentSnapshots",
                newName: "PURPOSEID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ConsentSnapshots",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ConsentSnapshots",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_UPDATED_AT",
                table: "ConsentSnapshots",
                newName: "LASTUPDATEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ConsentSnapshots",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ConsentSnapshots",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ConsentSnapshots",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ConsentSnapshots",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CURRENT_ACTION",
                table: "ConsentSnapshots",
                newName: "CURRENTACTION");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ConsentSnapshots",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ConsentSnapshots",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONSENT_VERSION",
                table: "ConsentSnapshots",
                newName: "CONSENTVERSION");

            migrationBuilder.RenameIndex(
                name: "IX_CONSENT_SNAPSHOTS_TENANT_ID_SUBJECT_ID_PURPOSE_ID",
                table: "ConsentSnapshots",
                newName: "IX_ConsentSnapshots_TENANTID_SUBJECTID_PURPOSEID");

            migrationBuilder.RenameIndex(
                name: "IX_CONSENT_SNAPSHOTS_PURPOSE_ID",
                table: "ConsentSnapshots",
                newName: "IX_ConsentSnapshots_PURPOSEID");

            migrationBuilder.RenameColumn(
                name: "USER_AGENT",
                table: "ConsentRecords",
                newName: "USERAGENT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "ConsentRecords",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SUBJECT_TYPE",
                table: "ConsentRecords",
                newName: "SUBJECTTYPE");

            migrationBuilder.RenameColumn(
                name: "SUBJECT_ID",
                table: "ConsentRecords",
                newName: "SUBJECTID");

            migrationBuilder.RenameColumn(
                name: "REGULATION_BASIS",
                table: "ConsentRecords",
                newName: "REGULATIONBASIS");

            migrationBuilder.RenameColumn(
                name: "RECORDED_AT",
                table: "ConsentRecords",
                newName: "RECORDEDAT");

            migrationBuilder.RenameColumn(
                name: "PURPOSE_ID",
                table: "ConsentRecords",
                newName: "PURPOSEID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ConsentRecords",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ConsentRecords",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ConsentRecords",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ConsentRecords",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IP_ADDRESS",
                table: "ConsentRecords",
                newName: "IPADDRESS");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ConsentRecords",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ConsentRecords",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ConsentRecords",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ConsentRecords",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "CONSENT_VERSION",
                table: "ConsentRecords",
                newName: "CONSENTVERSION");

            migrationBuilder.RenameColumn(
                name: "COLLECTION_METHOD",
                table: "ConsentRecords",
                newName: "COLLECTIONMETHOD");

            migrationBuilder.RenameIndex(
                name: "IX_CONSENT_RECORDS_TENANT_ID_SUBJECT_ID",
                table: "ConsentRecords",
                newName: "IX_ConsentRecords_TENANTID_SUBJECTID");

            migrationBuilder.RenameIndex(
                name: "IX_CONSENT_RECORDS_PURPOSE_ID",
                table: "ConsentRecords",
                newName: "IX_ConsentRecords_PURPOSEID");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "ConsentPurposes",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "REGULATION_PROFILE_ID",
                table: "ConsentPurposes",
                newName: "REGULATIONPROFILEID");

            migrationBuilder.RenameColumn(
                name: "NAME_AR",
                table: "ConsentPurposes",
                newName: "NAMEAR");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ConsentPurposes",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ConsentPurposes",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LEGAL_BASIS",
                table: "ConsentPurposes",
                newName: "LEGALBASIS");

            migrationBuilder.RenameColumn(
                name: "IS_REQUIRED",
                table: "ConsentPurposes",
                newName: "ISREQUIRED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ConsentPurposes",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ConsentPurposes",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DESCRIPTION_AR",
                table: "ConsentPurposes",
                newName: "DESCRIPTIONAR");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ConsentPurposes",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ConsentPurposes",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ConsentPurposes",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ConsentPurposes",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_CONSENT_PURPOSES_REGULATION_PROFILE_ID_KEY",
                table: "ConsentPurposes",
                newName: "IX_ConsentPurposes_REGULATIONPROFILEID_KEY");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "ComplianceReports",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "REPORT_TYPE",
                table: "ComplianceReports",
                newName: "REPORTTYPE");

            migrationBuilder.RenameColumn(
                name: "REGULATION_PROFILE_ID",
                table: "ComplianceReports",
                newName: "REGULATIONPROFILEID");

            migrationBuilder.RenameColumn(
                name: "PERIOD_START",
                table: "ComplianceReports",
                newName: "PERIODSTART");

            migrationBuilder.RenameColumn(
                name: "PERIOD_END",
                table: "ComplianceReports",
                newName: "PERIODEND");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ComplianceReports",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ComplianceReports",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_READY",
                table: "ComplianceReports",
                newName: "ISREADY");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ComplianceReports",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ComplianceReports",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "GENERATED_AT",
                table: "ComplianceReports",
                newName: "GENERATEDAT");

            migrationBuilder.RenameColumn(
                name: "FILE_URL",
                table: "ComplianceReports",
                newName: "FILEURL");

            migrationBuilder.RenameColumn(
                name: "FILE_SIZE_BYTES",
                table: "ComplianceReports",
                newName: "FILESIZEBYTES");

            migrationBuilder.RenameColumn(
                name: "ERROR_MESSAGE",
                table: "ComplianceReports",
                newName: "ERRORMESSAGE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ComplianceReports",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ComplianceReports",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ComplianceReports",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ComplianceReports",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_COMPLIANCE_REPORTS_TENANT_ID",
                table: "ComplianceReports",
                newName: "IX_ComplianceReports_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_COMPLIANCE_REPORTS_REGULATION_PROFILE_ID",
                table: "ComplianceReports",
                newName: "IX_ComplianceReports_REGULATIONPROFILEID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RetentionPolicies",
                table: "RetentionPolicies",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RetentionExecutions",
                table: "RetentionExecutions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_RegulationProfiles",
                table: "RegulationProfiles",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DsrStatusHistories",
                table: "DsrStatusHistories",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DsrModuleExecutions",
                table: "DsrModuleExecutions",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DataSubjectRequests",
                table: "DataSubjectRequests",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DataInventoryItems",
                table: "DataInventoryItems",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ConsentSnapshots",
                table: "ConsentSnapshots",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ConsentRecords",
                table: "ConsentRecords",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ConsentPurposes",
                table: "ConsentPurposes",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ComplianceReports",
                table: "ComplianceReports",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_TENANTID_MODULENAME_ENTITYNAME_FIELDNAME",
                table: "DataInventoryItems",
                columns: new[] { "TENANTID", "MODULENAME", "ENTITYNAME", "FIELDNAME" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ComplianceReports_RegulationProfiles_REGULATIONPROFILEID",
                table: "ComplianceReports",
                column: "REGULATIONPROFILEID",
                principalTable: "RegulationProfiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ConsentPurposes_RegulationProfiles_REGULATIONPROFILEID",
                table: "ConsentPurposes",
                column: "REGULATIONPROFILEID",
                principalTable: "RegulationProfiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ConsentRecords_ConsentPurposes_PURPOSEID",
                table: "ConsentRecords",
                column: "PURPOSEID",
                principalTable: "ConsentPurposes",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ConsentSnapshots_ConsentPurposes_PURPOSEID",
                table: "ConsentSnapshots",
                column: "PURPOSEID",
                principalTable: "ConsentPurposes",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DataSubjectRequests_RegulationProfiles_REGULATIONPROFILEID",
                table: "DataSubjectRequests",
                column: "REGULATIONPROFILEID",
                principalTable: "RegulationProfiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DsrModuleExecutions_DataSubjectRequests_DATASUBJECTREQUESTID",
                table: "DsrModuleExecutions",
                column: "DATASUBJECTREQUESTID",
                principalTable: "DataSubjectRequests",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_DsrStatusHistories_DataSubjectRequests_DATASUBJECTREQUESTID",
                table: "DsrStatusHistories",
                column: "DATASUBJECTREQUESTID",
                principalTable: "DataSubjectRequests",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RetentionExecutions_RetentionPolicies_RETENTIONPOLICYID",
                table: "RetentionExecutions",
                column: "RETENTIONPOLICYID",
                principalTable: "RetentionPolicies",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RetentionPolicies_RegulationProfiles_REGULATIONPROFILEID",
                table: "RetentionPolicies",
                column: "REGULATIONPROFILEID",
                principalTable: "RegulationProfiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
