using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.Oracle
{
    public partial class DEF005_TrialsRubricBreakdown : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "OVERALL_SCORE",
                schema: "ACADEMY",
                table: "Trials",
                type: "DECIMAL(4,2)",
                precision: 4,
                scale: 2,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "RUBRIC_BREAKDOWN_JSON",
                schema: "ACADEMY",
                table: "Trials",
                type: "CLOB",
                nullable: true
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trials_OverallScore_Range",
                schema: "ACADEMY",
                table: "Trials",
                sql: "\"OVERALL_SCORE\" IS NULL OR (\"OVERALL_SCORE\" >= 0 AND \"OVERALL_SCORE\" <= 10)"
            );
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Trials_OverallScore_Range",
                schema: "ACADEMY",
                table: "Trials"
            );
            migrationBuilder.DropColumn(name: "OVERALL_SCORE", schema: "ACADEMY", table: "Trials");
            migrationBuilder.DropColumn(
                name: "RUBRIC_BREAKDOWN_JSON",
                schema: "ACADEMY",
                table: "Trials"
            );
        }
    }
}
