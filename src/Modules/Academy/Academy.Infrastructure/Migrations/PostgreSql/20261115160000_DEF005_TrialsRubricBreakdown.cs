using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.PostgreSql
{
    public partial class DEF005_TrialsRubricBreakdown : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "overall_score",
                schema: "academy",
                table: "Trials",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "rubric_breakdown_json",
                schema: "academy",
                table: "Trials",
                type: "jsonb",
                nullable: true
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trials_OverallScore_Range",
                schema: "academy",
                table: "Trials",
                sql: "overall_score IS NULL OR (overall_score >= 0 AND overall_score <= 10)"
            );
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Trials_OverallScore_Range",
                schema: "academy",
                table: "Trials"
            );

            migrationBuilder.DropColumn(name: "overall_score", schema: "academy", table: "Trials");

            migrationBuilder.DropColumn(
                name: "rubric_breakdown_json",
                schema: "academy",
                table: "Trials"
            );
        }
    }
}
