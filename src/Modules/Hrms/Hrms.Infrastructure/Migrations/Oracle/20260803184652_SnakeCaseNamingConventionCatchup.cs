using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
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
            migrationBuilder.DropPrimaryKey(
                name: "PK_Qualifications",
                table: "Qualifications");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Certifications",
                table: "Certifications");

            migrationBuilder.DropPrimaryKey(
                name: "PK_StaffMembers",
                table: "StaffMembers");

            migrationBuilder.DropPrimaryKey(
                name: "PK_StaffCompetencies",
                table: "StaffCompetencies");

            migrationBuilder.DropPrimaryKey(
                name: "PK_StaffAvailabilities",
                table: "StaffAvailabilities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_StaffAssignments",
                table: "StaffAssignments");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EmploymentRecords",
                table: "EmploymentRecords");

            migrationBuilder.RenameTable(
                name: "Qualifications",
                newName: "QUALIFICATIONS");

            migrationBuilder.RenameTable(
                name: "Certifications",
                newName: "CERTIFICATIONS");

            migrationBuilder.RenameTable(
                name: "StaffMembers",
                newName: "STAFF_MEMBERS");

            migrationBuilder.RenameTable(
                name: "StaffCompetencies",
                newName: "STAFF_COMPETENCIES");

            migrationBuilder.RenameTable(
                name: "StaffAvailabilities",
                newName: "STAFF_AVAILABILITIES");

            migrationBuilder.RenameTable(
                name: "StaffAssignments",
                newName: "STAFF_ASSIGNMENTS");

            migrationBuilder.RenameTable(
                name: "EmploymentRecords",
                newName: "EMPLOYMENT_RECORDS");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "QUALIFICATIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STAFFMEMBERID",
                table: "QUALIFICATIONS",
                newName: "STAFF_MEMBER_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "QUALIFICATIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "QUALIFICATIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "QUALIFICATIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "QUALIFICATIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "QUALIFICATIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "QUALIFICATIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "QUALIFICATIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "QUALIFICATIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "AWARDEDON",
                table: "QUALIFICATIONS",
                newName: "AWARDED_ON");

            migrationBuilder.RenameIndex(
                name: "IX_Qualifications_TENANTID",
                table: "QUALIFICATIONS",
                newName: "IX_QUALIFICATIONS_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "CERTIFICATIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STAFFMEMBERID",
                table: "CERTIFICATIONS",
                newName: "STAFF_MEMBER_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "CERTIFICATIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "CERTIFICATIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISSUEDON",
                table: "CERTIFICATIONS",
                newName: "ISSUED_ON");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "CERTIFICATIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "CERTIFICATIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "EXPIRESON",
                table: "CERTIFICATIONS",
                newName: "EXPIRES_ON");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "CERTIFICATIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "CERTIFICATIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "CERTIFICATIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "CERTIFICATIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_Certifications_TENANTID",
                table: "CERTIFICATIONS",
                newName: "IX_CERTIFICATIONS_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "STAFF_MEMBERS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "STAFF_MEMBERS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "STAFF_MEMBERS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTNAME",
                table: "STAFF_MEMBERS",
                newName: "LAST_NAME");

            migrationBuilder.RenameColumn(
                name: "JOBTITLE",
                table: "STAFF_MEMBERS",
                newName: "JOB_TITLE");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "STAFF_MEMBERS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "STAFF_MEMBERS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDENTITYUSERID",
                table: "STAFF_MEMBERS",
                newName: "IDENTITY_USER_ID");

            migrationBuilder.RenameColumn(
                name: "FIRSTNAME",
                table: "STAFF_MEMBERS",
                newName: "FIRST_NAME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "STAFF_MEMBERS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "STAFF_MEMBERS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "STAFF_MEMBERS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "STAFF_MEMBERS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_StaffMembers_TENANTID",
                table: "STAFF_MEMBERS",
                newName: "IX_STAFF_MEMBERS_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "STAFF_COMPETENCIES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STAFFMEMBERID",
                table: "STAFF_COMPETENCIES",
                newName: "STAFF_MEMBER_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "STAFF_COMPETENCIES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "STAFF_COMPETENCIES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "STAFF_COMPETENCIES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "STAFF_COMPETENCIES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "STAFF_COMPETENCIES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "STAFF_COMPETENCIES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "STAFF_COMPETENCIES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "STAFF_COMPETENCIES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COMPETENCYNAME",
                table: "STAFF_COMPETENCIES",
                newName: "COMPETENCY_NAME");

            migrationBuilder.RenameIndex(
                name: "IX_StaffCompetencies_TENANTID",
                table: "STAFF_COMPETENCIES",
                newName: "IX_STAFF_COMPETENCIES_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "STAFF_AVAILABILITIES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STARTTIME",
                table: "STAFF_AVAILABILITIES",
                newName: "START_TIME");

            migrationBuilder.RenameColumn(
                name: "STAFFMEMBERID",
                table: "STAFF_AVAILABILITIES",
                newName: "STAFF_MEMBER_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "STAFF_AVAILABILITIES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "STAFF_AVAILABILITIES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "STAFF_AVAILABILITIES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISAVAILABLE",
                table: "STAFF_AVAILABILITIES",
                newName: "IS_AVAILABLE");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "STAFF_AVAILABILITIES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ENDTIME",
                table: "STAFF_AVAILABILITIES",
                newName: "END_TIME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "STAFF_AVAILABILITIES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "STAFF_AVAILABILITIES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DAYOFWEEK",
                table: "STAFF_AVAILABILITIES",
                newName: "DAY_OF_WEEK");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "STAFF_AVAILABILITIES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "STAFF_AVAILABILITIES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_StaffAvailabilities_TENANTID",
                table: "STAFF_AVAILABILITIES",
                newName: "IX_STAFF_AVAILABILITIES_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "VALIDTO",
                table: "STAFF_ASSIGNMENTS",
                newName: "VALID_TO");

            migrationBuilder.RenameColumn(
                name: "VALIDFROM",
                table: "STAFF_ASSIGNMENTS",
                newName: "VALID_FROM");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "STAFF_ASSIGNMENTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STAFFMEMBERID",
                table: "STAFF_ASSIGNMENTS",
                newName: "STAFF_MEMBER_ID");

            migrationBuilder.RenameColumn(
                name: "ORGANIZATIONUNITID",
                table: "STAFF_ASSIGNMENTS",
                newName: "ORGANIZATION_UNIT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "STAFF_ASSIGNMENTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "STAFF_ASSIGNMENTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "STAFF_ASSIGNMENTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "STAFF_ASSIGNMENTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "STAFF_ASSIGNMENTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "STAFF_ASSIGNMENTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "STAFF_ASSIGNMENTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "STAFF_ASSIGNMENTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNMENTTYPE",
                table: "STAFF_ASSIGNMENTS",
                newName: "ASSIGNMENT_TYPE");

            migrationBuilder.RenameIndex(
                name: "IX_StaffAssignments_TENANTID",
                table: "STAFF_ASSIGNMENTS",
                newName: "IX_STAFF_ASSIGNMENTS_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "EMPLOYMENT_RECORDS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "STARTDATE",
                table: "EMPLOYMENT_RECORDS",
                newName: "START_DATE");

            migrationBuilder.RenameColumn(
                name: "STAFFMEMBERID",
                table: "EMPLOYMENT_RECORDS",
                newName: "STAFF_MEMBER_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "EMPLOYMENT_RECORDS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "EMPLOYMENT_RECORDS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "EMPLOYMENT_RECORDS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "EMPLOYMENT_RECORDS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ENDDATE",
                table: "EMPLOYMENT_RECORDS",
                newName: "END_DATE");

            migrationBuilder.RenameColumn(
                name: "EMPLOYMENTTYPE",
                table: "EMPLOYMENT_RECORDS",
                newName: "EMPLOYMENT_TYPE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "EMPLOYMENT_RECORDS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "EMPLOYMENT_RECORDS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "EMPLOYMENT_RECORDS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "EMPLOYMENT_RECORDS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_EmploymentRecords_TENANTID",
                table: "EMPLOYMENT_RECORDS",
                newName: "IX_EMPLOYMENT_RECORDS_TENANT_ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_QUALIFICATIONS",
                table: "QUALIFICATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CERTIFICATIONS",
                table: "CERTIFICATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_STAFF_MEMBERS",
                table: "STAFF_MEMBERS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_STAFF_COMPETENCIES",
                table: "STAFF_COMPETENCIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_STAFF_AVAILABILITIES",
                table: "STAFF_AVAILABILITIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_STAFF_ASSIGNMENTS",
                table: "STAFF_ASSIGNMENTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EMPLOYMENT_RECORDS",
                table: "EMPLOYMENT_RECORDS",
                column: "ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_QUALIFICATIONS",
                table: "QUALIFICATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CERTIFICATIONS",
                table: "CERTIFICATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_STAFF_MEMBERS",
                table: "STAFF_MEMBERS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_STAFF_COMPETENCIES",
                table: "STAFF_COMPETENCIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_STAFF_AVAILABILITIES",
                table: "STAFF_AVAILABILITIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_STAFF_ASSIGNMENTS",
                table: "STAFF_ASSIGNMENTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_EMPLOYMENT_RECORDS",
                table: "EMPLOYMENT_RECORDS");

            migrationBuilder.RenameTable(
                name: "QUALIFICATIONS",
                newName: "Qualifications");

            migrationBuilder.RenameTable(
                name: "CERTIFICATIONS",
                newName: "Certifications");

            migrationBuilder.RenameTable(
                name: "STAFF_MEMBERS",
                newName: "StaffMembers");

            migrationBuilder.RenameTable(
                name: "STAFF_COMPETENCIES",
                newName: "StaffCompetencies");

            migrationBuilder.RenameTable(
                name: "STAFF_AVAILABILITIES",
                newName: "StaffAvailabilities");

            migrationBuilder.RenameTable(
                name: "STAFF_ASSIGNMENTS",
                newName: "StaffAssignments");

            migrationBuilder.RenameTable(
                name: "EMPLOYMENT_RECORDS",
                newName: "EmploymentRecords");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "Qualifications",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "STAFF_MEMBER_ID",
                table: "Qualifications",
                newName: "STAFFMEMBERID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Qualifications",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Qualifications",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Qualifications",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Qualifications",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Qualifications",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Qualifications",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Qualifications",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Qualifications",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "AWARDED_ON",
                table: "Qualifications",
                newName: "AWARDEDON");

            migrationBuilder.RenameIndex(
                name: "IX_QUALIFICATIONS_TENANT_ID",
                table: "Qualifications",
                newName: "IX_Qualifications_TENANTID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "Certifications",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "STAFF_MEMBER_ID",
                table: "Certifications",
                newName: "STAFFMEMBERID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Certifications",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Certifications",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Certifications",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Certifications",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ISSUED_ON",
                table: "Certifications",
                newName: "ISSUEDON");

            migrationBuilder.RenameColumn(
                name: "EXPIRES_ON",
                table: "Certifications",
                newName: "EXPIRESON");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Certifications",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Certifications",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Certifications",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Certifications",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_CERTIFICATIONS_TENANT_ID",
                table: "Certifications",
                newName: "IX_Certifications_TENANTID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "StaffMembers",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "StaffMembers",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "StaffMembers",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_NAME",
                table: "StaffMembers",
                newName: "LASTNAME");

            migrationBuilder.RenameColumn(
                name: "JOB_TITLE",
                table: "StaffMembers",
                newName: "JOBTITLE");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "StaffMembers",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "StaffMembers",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "IDENTITY_USER_ID",
                table: "StaffMembers",
                newName: "IDENTITYUSERID");

            migrationBuilder.RenameColumn(
                name: "FIRST_NAME",
                table: "StaffMembers",
                newName: "FIRSTNAME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "StaffMembers",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "StaffMembers",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "StaffMembers",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "StaffMembers",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_STAFF_MEMBERS_TENANT_ID",
                table: "StaffMembers",
                newName: "IX_StaffMembers_TENANTID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "StaffCompetencies",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "STAFF_MEMBER_ID",
                table: "StaffCompetencies",
                newName: "STAFFMEMBERID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "StaffCompetencies",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "StaffCompetencies",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "StaffCompetencies",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "StaffCompetencies",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "StaffCompetencies",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "StaffCompetencies",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "StaffCompetencies",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "StaffCompetencies",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COMPETENCY_NAME",
                table: "StaffCompetencies",
                newName: "COMPETENCYNAME");

            migrationBuilder.RenameIndex(
                name: "IX_STAFF_COMPETENCIES_TENANT_ID",
                table: "StaffCompetencies",
                newName: "IX_StaffCompetencies_TENANTID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "StaffAvailabilities",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "START_TIME",
                table: "StaffAvailabilities",
                newName: "STARTTIME");

            migrationBuilder.RenameColumn(
                name: "STAFF_MEMBER_ID",
                table: "StaffAvailabilities",
                newName: "STAFFMEMBERID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "StaffAvailabilities",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "StaffAvailabilities",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "StaffAvailabilities",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_AVAILABLE",
                table: "StaffAvailabilities",
                newName: "ISAVAILABLE");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "StaffAvailabilities",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "END_TIME",
                table: "StaffAvailabilities",
                newName: "ENDTIME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "StaffAvailabilities",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "StaffAvailabilities",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DAY_OF_WEEK",
                table: "StaffAvailabilities",
                newName: "DAYOFWEEK");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "StaffAvailabilities",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "StaffAvailabilities",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_STAFF_AVAILABILITIES_TENANT_ID",
                table: "StaffAvailabilities",
                newName: "IX_StaffAvailabilities_TENANTID");

            migrationBuilder.RenameColumn(
                name: "VALID_TO",
                table: "StaffAssignments",
                newName: "VALIDTO");

            migrationBuilder.RenameColumn(
                name: "VALID_FROM",
                table: "StaffAssignments",
                newName: "VALIDFROM");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "StaffAssignments",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "STAFF_MEMBER_ID",
                table: "StaffAssignments",
                newName: "STAFFMEMBERID");

            migrationBuilder.RenameColumn(
                name: "ORGANIZATION_UNIT_ID",
                table: "StaffAssignments",
                newName: "ORGANIZATIONUNITID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "StaffAssignments",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "StaffAssignments",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "StaffAssignments",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "StaffAssignments",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "StaffAssignments",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "StaffAssignments",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "StaffAssignments",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "StaffAssignments",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNMENT_TYPE",
                table: "StaffAssignments",
                newName: "ASSIGNMENTTYPE");

            migrationBuilder.RenameIndex(
                name: "IX_STAFF_ASSIGNMENTS_TENANT_ID",
                table: "StaffAssignments",
                newName: "IX_StaffAssignments_TENANTID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "EmploymentRecords",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "START_DATE",
                table: "EmploymentRecords",
                newName: "STARTDATE");

            migrationBuilder.RenameColumn(
                name: "STAFF_MEMBER_ID",
                table: "EmploymentRecords",
                newName: "STAFFMEMBERID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "EmploymentRecords",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "EmploymentRecords",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "EmploymentRecords",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "EmploymentRecords",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "END_DATE",
                table: "EmploymentRecords",
                newName: "ENDDATE");

            migrationBuilder.RenameColumn(
                name: "EMPLOYMENT_TYPE",
                table: "EmploymentRecords",
                newName: "EMPLOYMENTTYPE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "EmploymentRecords",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "EmploymentRecords",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "EmploymentRecords",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "EmploymentRecords",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_EMPLOYMENT_RECORDS_TENANT_ID",
                table: "EmploymentRecords",
                newName: "IX_EmploymentRecords_TENANTID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Qualifications",
                table: "Qualifications",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Certifications",
                table: "Certifications",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StaffMembers",
                table: "StaffMembers",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StaffCompetencies",
                table: "StaffCompetencies",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StaffAvailabilities",
                table: "StaffAvailabilities",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StaffAssignments",
                table: "StaffAssignments",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EmploymentRecords",
                table: "EmploymentRecords",
                column: "ID");
        }
    }
}
