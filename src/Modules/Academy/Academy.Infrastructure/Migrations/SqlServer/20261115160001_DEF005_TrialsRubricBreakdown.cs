using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.SqlServer
{
    public partial class DEF005_TrialsRubricBreakdown : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "OverallScore",
                schema: "academy",
                table: "Trials",
                type: "decimal(4,2)",
                precision: 4,
                scale: 2,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "RubricBreakdownJson",
                schema: "academy",
                table: "Trials",
                type: "nvarchar(max)",
                nullable: true
            );

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trials_OverallScore_Range",
                schema: "academy",
                table: "Trials",
                sql: "[OverallScore] IS NULL OR ([OverallScore] >= 0 AND [OverallScore] <= 10)"
            );
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Trials_OverallScore_Range",
                schema: "academy",
                table: "Trials"
            );
            migrationBuilder.DropColumn(name: "OverallScore", schema: "academy", table: "Trials");
            migrationBuilder.DropColumn(
                name: "RubricBreakdownJson",
                schema: "academy",
                table: "Trials"
            );
        }
    }
}
