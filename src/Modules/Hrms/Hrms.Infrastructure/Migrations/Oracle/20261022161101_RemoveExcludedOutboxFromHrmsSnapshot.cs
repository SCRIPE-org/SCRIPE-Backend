using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RemoveExcludedOutboxFromHrmsSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "HRMS");

            migrationBuilder.RenameTable(
                name: "STAFF_MEMBERS",
                newName: "STAFF_MEMBERS",
                newSchema: "HRMS");

            migrationBuilder.RenameTable(
                name: "STAFF_COMPETENCIES",
                newName: "STAFF_COMPETENCIES",
                newSchema: "HRMS");

            migrationBuilder.RenameTable(
                name: "STAFF_AVAILABILITIES",
                newName: "STAFF_AVAILABILITIES",
                newSchema: "HRMS");

            migrationBuilder.RenameTable(
                name: "STAFF_ASSIGNMENTS",
                newName: "STAFF_ASSIGNMENTS",
                newSchema: "HRMS");

            migrationBuilder.RenameTable(
                name: "QUALIFICATIONS",
                newName: "QUALIFICATIONS",
                newSchema: "HRMS");

            migrationBuilder.RenameTable(
                name: "EMPLOYMENT_RECORDS",
                newName: "EMPLOYMENT_RECORDS",
                newSchema: "HRMS");

            migrationBuilder.RenameTable(
                name: "CERTIFICATIONS",
                newName: "CERTIFICATIONS",
                newSchema: "HRMS");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "STAFF_MEMBERS",
                schema: "HRMS",
                newName: "STAFF_MEMBERS");

            migrationBuilder.RenameTable(
                name: "STAFF_COMPETENCIES",
                schema: "HRMS",
                newName: "STAFF_COMPETENCIES");

            migrationBuilder.RenameTable(
                name: "STAFF_AVAILABILITIES",
                schema: "HRMS",
                newName: "STAFF_AVAILABILITIES");

            migrationBuilder.RenameTable(
                name: "STAFF_ASSIGNMENTS",
                schema: "HRMS",
                newName: "STAFF_ASSIGNMENTS");

            migrationBuilder.RenameTable(
                name: "QUALIFICATIONS",
                schema: "HRMS",
                newName: "QUALIFICATIONS");

            migrationBuilder.RenameTable(
                name: "EMPLOYMENT_RECORDS",
                schema: "HRMS",
                newName: "EMPLOYMENT_RECORDS");

            migrationBuilder.RenameTable(
                name: "CERTIFICATIONS",
                schema: "HRMS",
                newName: "CERTIFICATIONS");
        }
    }
}
