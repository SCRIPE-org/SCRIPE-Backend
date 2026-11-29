using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddStaffMemberFullName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FULL_NAME",
                schema: "HRMS",
                table: "STAFF_MEMBERS",
                type: "VARCHAR2(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "SORT_ORDER",
                schema: "HRMS",
                table: "JOB_GRADES",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "NUMBER(10)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FULL_NAME",
                schema: "HRMS",
                table: "STAFF_MEMBERS");

            migrationBuilder.AlterColumn<int>(
                name: "SORT_ORDER",
                schema: "HRMS",
                table: "JOB_GRADES",
                type: "NUMBER(10)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "NUMBER(10)",
                oldDefaultValue: 0);
        }
    }
}
