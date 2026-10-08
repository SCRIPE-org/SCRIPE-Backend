using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddTimeZone type.
    /// </summary>
    public partial class AddTimeZone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "COUNTRY_CODE",
                table: "TENANTS",
                type: "VARCHAR2(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TIME_ZONE",
                table: "TENANTS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "CREATED_AT",
                table: "SIGNUP_SESSIONS",
                type: "TIMESTAMP",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "TIMESTAMP",
                oldDefaultValueSql: "GETUTCDATE()");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "COUNTRY_CODE",
                table: "TENANTS");

            migrationBuilder.DropColumn(
                name: "TIME_ZONE",
                table: "TENANTS");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CREATED_AT",
                table: "SIGNUP_SESSIONS",
                type: "TIMESTAMP",
                nullable: false,
                defaultValueSql: "GETUTCDATE()",
                oldClrType: typeof(DateTime),
                oldType: "TIMESTAMP");
        }
    }
}
