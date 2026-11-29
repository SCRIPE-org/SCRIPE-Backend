using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddCandidateInterviewRescheduleReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RESCHEDULE_REASON",
                schema: "HRMS",
                table: "CANDIDATE_INTERVIEWS",
                type: "VARCHAR2(1000)",
                maxLength: 1000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RESCHEDULE_REASON",
                schema: "HRMS",
                table: "CANDIDATE_INTERVIEWS");
        }
    }
}
