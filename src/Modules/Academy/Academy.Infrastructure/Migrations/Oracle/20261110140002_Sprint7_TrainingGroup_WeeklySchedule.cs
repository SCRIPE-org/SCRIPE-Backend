using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.Oracle
{
    public partial class Sprint7_TrainingGroup_WeeklySchedule : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SCHEDULE_DAYS_OF_WEEK",
                schema: "ACADEMY",
                table: "TrainingGroups",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SCHEDULE_START_TIME",
                schema: "ACADEMY",
                table: "TrainingGroups",
                type: "VARCHAR2(10)",
                maxLength: 10,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SCHEDULE_END_TIME",
                schema: "ACADEMY",
                table: "TrainingGroups",
                type: "VARCHAR2(10)",
                maxLength: 10,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SCHEDULE_TIME_ZONE_ID",
                schema: "ACADEMY",
                table: "TrainingGroups",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true
            );
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SCHEDULE_DAYS_OF_WEEK",
                schema: "ACADEMY",
                table: "TrainingGroups"
            );
            migrationBuilder.DropColumn(
                name: "SCHEDULE_START_TIME",
                schema: "ACADEMY",
                table: "TrainingGroups"
            );
            migrationBuilder.DropColumn(
                name: "SCHEDULE_END_TIME",
                schema: "ACADEMY",
                table: "TrainingGroups"
            );
            migrationBuilder.DropColumn(
                name: "SCHEDULE_TIME_ZONE_ID",
                schema: "ACADEMY",
                table: "TrainingGroups"
            );
        }
    }
}
