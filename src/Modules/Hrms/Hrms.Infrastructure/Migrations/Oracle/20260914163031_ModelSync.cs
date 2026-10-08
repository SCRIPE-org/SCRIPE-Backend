using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the ModelSync type.
    /// </summary>
    public partial class ModelSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "STAFF_COMPETENCIES",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "LEVEL",
                table: "STAFF_COMPETENCIES",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "START_TIME",
                table: "STAFF_AVAILABILITIES",
                type: "VARCHAR2(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "STAFF_AVAILABILITIES",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "END_TIME",
                table: "STAFF_AVAILABILITIES",
                type: "VARCHAR2(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "STAFF_ASSIGNMENTS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "ORGANIZATION_UNIT_ID",
                table: "STAFF_ASSIGNMENTS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "ASSIGNMENT_TYPE",
                table: "STAFF_ASSIGNMENTS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "QUALIFICATIONS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "EMPLOYMENT_RECORDS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "EMPLOYMENT_TYPE",
                table: "EMPLOYMENT_RECORDS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "CERTIFICATIONS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "STAFF_COMPETENCIES",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "LEVEL",
                table: "STAFF_COMPETENCIES",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "START_TIME",
                table: "STAFF_AVAILABILITIES",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(10)",
                oldMaxLength: 10);

            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "STAFF_AVAILABILITIES",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "END_TIME",
                table: "STAFF_AVAILABILITIES",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(10)",
                oldMaxLength: 10);

            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "STAFF_ASSIGNMENTS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "ORGANIZATION_UNIT_ID",
                table: "STAFF_ASSIGNMENTS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "ASSIGNMENT_TYPE",
                table: "STAFF_ASSIGNMENTS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "QUALIFICATIONS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "EMPLOYMENT_RECORDS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "EMPLOYMENT_TYPE",
                table: "EMPLOYMENT_RECORDS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "STAFF_MEMBER_ID",
                table: "CERTIFICATIONS",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100);
        }
    }
}
