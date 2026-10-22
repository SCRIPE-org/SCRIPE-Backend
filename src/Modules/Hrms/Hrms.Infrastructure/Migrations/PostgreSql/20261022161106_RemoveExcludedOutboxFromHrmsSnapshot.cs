using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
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
                name: "staff_members",
                newName: "staff_members",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "staff_competencies",
                newName: "staff_competencies",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "staff_availabilities",
                newName: "staff_availabilities",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "staff_assignments",
                newName: "staff_assignments",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "qualifications",
                newName: "qualifications",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "employment_records",
                newName: "employment_records",
                newSchema: "hrms");

            migrationBuilder.RenameTable(
                name: "certifications",
                newName: "certifications",
                newSchema: "hrms");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "staff_members",
                schema: "hrms",
                newName: "staff_members");

            migrationBuilder.RenameTable(
                name: "staff_competencies",
                schema: "hrms",
                newName: "staff_competencies");

            migrationBuilder.RenameTable(
                name: "staff_availabilities",
                schema: "hrms",
                newName: "staff_availabilities");

            migrationBuilder.RenameTable(
                name: "staff_assignments",
                schema: "hrms",
                newName: "staff_assignments");

            migrationBuilder.RenameTable(
                name: "qualifications",
                schema: "hrms",
                newName: "qualifications");

            migrationBuilder.RenameTable(
                name: "employment_records",
                schema: "hrms",
                newName: "employment_records");

            migrationBuilder.RenameTable(
                name: "certifications",
                schema: "hrms",
                newName: "certifications");
        }
    }
}
