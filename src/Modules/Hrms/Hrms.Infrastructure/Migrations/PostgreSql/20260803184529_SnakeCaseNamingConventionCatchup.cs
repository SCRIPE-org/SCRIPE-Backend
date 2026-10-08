using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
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
                newName: "qualifications");

            migrationBuilder.RenameTable(
                name: "Certifications",
                newName: "certifications");

            migrationBuilder.RenameTable(
                name: "StaffMembers",
                newName: "staff_members");

            migrationBuilder.RenameTable(
                name: "StaffCompetencies",
                newName: "staff_competencies");

            migrationBuilder.RenameTable(
                name: "StaffAvailabilities",
                newName: "staff_availabilities");

            migrationBuilder.RenameTable(
                name: "StaffAssignments",
                newName: "staff_assignments");

            migrationBuilder.RenameTable(
                name: "EmploymentRecords",
                newName: "employment_records");

            migrationBuilder.RenameIndex(
                name: "IX_Qualifications_tenant_id",
                table: "qualifications",
                newName: "IX_qualifications_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_Certifications_tenant_id",
                table: "certifications",
                newName: "IX_certifications_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_StaffMembers_tenant_id",
                table: "staff_members",
                newName: "IX_staff_members_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_StaffCompetencies_tenant_id",
                table: "staff_competencies",
                newName: "IX_staff_competencies_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_StaffAvailabilities_tenant_id",
                table: "staff_availabilities",
                newName: "IX_staff_availabilities_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_StaffAssignments_tenant_id",
                table: "staff_assignments",
                newName: "IX_staff_assignments_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_EmploymentRecords_tenant_id",
                table: "employment_records",
                newName: "IX_employment_records_tenant_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_qualifications",
                table: "qualifications",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_certifications",
                table: "certifications",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_staff_members",
                table: "staff_members",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_staff_competencies",
                table: "staff_competencies",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_staff_availabilities",
                table: "staff_availabilities",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_staff_assignments",
                table: "staff_assignments",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_employment_records",
                table: "employment_records",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_qualifications",
                table: "qualifications");

            migrationBuilder.DropPrimaryKey(
                name: "PK_certifications",
                table: "certifications");

            migrationBuilder.DropPrimaryKey(
                name: "PK_staff_members",
                table: "staff_members");

            migrationBuilder.DropPrimaryKey(
                name: "PK_staff_competencies",
                table: "staff_competencies");

            migrationBuilder.DropPrimaryKey(
                name: "PK_staff_availabilities",
                table: "staff_availabilities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_staff_assignments",
                table: "staff_assignments");

            migrationBuilder.DropPrimaryKey(
                name: "PK_employment_records",
                table: "employment_records");

            migrationBuilder.RenameTable(
                name: "qualifications",
                newName: "Qualifications");

            migrationBuilder.RenameTable(
                name: "certifications",
                newName: "Certifications");

            migrationBuilder.RenameTable(
                name: "staff_members",
                newName: "StaffMembers");

            migrationBuilder.RenameTable(
                name: "staff_competencies",
                newName: "StaffCompetencies");

            migrationBuilder.RenameTable(
                name: "staff_availabilities",
                newName: "StaffAvailabilities");

            migrationBuilder.RenameTable(
                name: "staff_assignments",
                newName: "StaffAssignments");

            migrationBuilder.RenameTable(
                name: "employment_records",
                newName: "EmploymentRecords");

            migrationBuilder.RenameIndex(
                name: "IX_qualifications_tenant_id",
                table: "Qualifications",
                newName: "IX_Qualifications_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_certifications_tenant_id",
                table: "Certifications",
                newName: "IX_Certifications_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_staff_members_tenant_id",
                table: "StaffMembers",
                newName: "IX_StaffMembers_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_staff_competencies_tenant_id",
                table: "StaffCompetencies",
                newName: "IX_StaffCompetencies_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_staff_availabilities_tenant_id",
                table: "StaffAvailabilities",
                newName: "IX_StaffAvailabilities_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_staff_assignments_tenant_id",
                table: "StaffAssignments",
                newName: "IX_StaffAssignments_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_employment_records_tenant_id",
                table: "EmploymentRecords",
                newName: "IX_EmploymentRecords_tenant_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Qualifications",
                table: "Qualifications",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Certifications",
                table: "Certifications",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StaffMembers",
                table: "StaffMembers",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StaffCompetencies",
                table: "StaffCompetencies",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StaffAvailabilities",
                table: "StaffAvailabilities",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_StaffAssignments",
                table: "StaffAssignments",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_EmploymentRecords",
                table: "EmploymentRecords",
                column: "id");
        }
    }
}
