using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class RemoveExcludedOutboxFromHrmsSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "hrms");

            migrationBuilder.RenameTable(
                name: "StaffMembers",
                newName: "StaffMembers",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "StaffCompetencies",
                newName: "StaffCompetencies",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "StaffAvailabilities",
                newName: "StaffAvailabilities",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "StaffAssignments",
                newName: "StaffAssignments",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "Qualifications",
                newName: "Qualifications",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "EmploymentRecords",
                newName: "EmploymentRecords",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "Certifications",
                newName: "Certifications",
                newSchema: "hrms");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "StaffMembers",
                schema: "hrms",
                newName: "StaffMembers");

            migrationBuilder.RenameTable(
                name: "StaffCompetencies",
                schema: "hrms",
                newName: "StaffCompetencies");

            migrationBuilder.RenameTable(
                name: "StaffAvailabilities",
                schema: "hrms",
                newName: "StaffAvailabilities");

            migrationBuilder.RenameTable(
                name: "StaffAssignments",
                schema: "hrms",
                newName: "StaffAssignments");

            migrationBuilder.RenameTable(
                name: "Qualifications",
                schema: "hrms",
                newName: "Qualifications");

            migrationBuilder.RenameTable(
                name: "EmploymentRecords",
                schema: "hrms",
                newName: "EmploymentRecords");

            migrationBuilder.RenameTable(
                name: "Certifications",
                schema: "hrms",
                newName: "Certifications");
        }
    }
}
