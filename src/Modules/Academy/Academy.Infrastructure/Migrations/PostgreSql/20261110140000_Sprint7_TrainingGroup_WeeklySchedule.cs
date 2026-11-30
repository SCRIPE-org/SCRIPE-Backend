using Academy.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.PostgreSql
{
    public partial class Sprint7_TrainingGroup_WeeklySchedule : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "schedule_days_of_week",
                schema: "academy",
                table: "TrainingGroups",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "schedule_start_time",
                schema: "academy",
                table: "TrainingGroups",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "schedule_end_time",
                schema: "academy",
                table: "TrainingGroups",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "schedule_time_zone_id",
                schema: "academy",
                table: "TrainingGroups",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true
            );
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "schedule_days_of_week",
                schema: "academy",
                table: "TrainingGroups"
            );

            migrationBuilder.DropColumn(
                name: "schedule_start_time",
                schema: "academy",
                table: "TrainingGroups"
            );

            migrationBuilder.DropColumn(
                name: "schedule_end_time",
                schema: "academy",
                table: "TrainingGroups"
            );

            migrationBuilder.DropColumn(
                name: "schedule_time_zone_id",
                schema: "academy",
                table: "TrainingGroups"
            );
        }
    }
}
