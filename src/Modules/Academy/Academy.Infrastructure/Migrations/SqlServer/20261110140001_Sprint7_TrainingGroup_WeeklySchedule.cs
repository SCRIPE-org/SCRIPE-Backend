using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.SqlServer
{
    public partial class Sprint7_TrainingGroup_WeeklySchedule : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ScheduleDaysOfWeek",
                schema: "academy",
                table: "TrainingGroups",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ScheduleStartTime",
                schema: "academy",
                table: "TrainingGroups",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ScheduleEndTime",
                schema: "academy",
                table: "TrainingGroups",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ScheduleTimeZoneId",
                schema: "academy",
                table: "TrainingGroups",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true
            );
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ScheduleDaysOfWeek",
                schema: "academy",
                table: "TrainingGroups"
            );
            migrationBuilder.DropColumn(
                name: "ScheduleStartTime",
                schema: "academy",
                table: "TrainingGroups"
            );
            migrationBuilder.DropColumn(
                name: "ScheduleEndTime",
                schema: "academy",
                table: "TrainingGroups"
            );
            migrationBuilder.DropColumn(
                name: "ScheduleTimeZoneId",
                schema: "academy",
                table: "TrainingGroups"
            );
        }
    }
}
