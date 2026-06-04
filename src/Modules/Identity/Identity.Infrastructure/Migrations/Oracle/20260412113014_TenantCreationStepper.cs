using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class TenantCreationStepper : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ADMINS_EMAIL",
                table: "ADMINS");

            migrationBuilder.AlterColumn<string>(
                name: "EMAIL",
                table: "ADMINS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "VARCHAR2(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ACCOUNTSETUPTOKENEXPIRY",
                table: "ADMINS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ACCOUNTSETUPTOKENHASH",
                table: "ADMINS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ISACCOUNTACTIVATED",
                table: "ADMINS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_ACCOUNTSETUPTOKENHASH",
                table: "ADMINS",
                column: "ACCOUNTSETUPTOKENHASH");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_TENANTID_EMAIL",
                table: "ADMINS",
                columns: new[] { "TENANTID", "EMAIL" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ADMINS_ACCOUNTSETUPTOKENHASH",
                table: "ADMINS");

            migrationBuilder.DropIndex(
                name: "IX_ADMINS_TENANTID_EMAIL",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "ACCOUNTSETUPTOKENEXPIRY",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "ACCOUNTSETUPTOKENHASH",
                table: "ADMINS");

            migrationBuilder.DropColumn(
                name: "ISACCOUNTACTIVATED",
                table: "ADMINS");

            migrationBuilder.AlterColumn<string>(
                name: "EMAIL",
                table: "ADMINS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(200)",
                oldMaxLength: 200);

            migrationBuilder.CreateIndex(
                name: "IX_ADMINS_EMAIL",
                table: "ADMINS",
                column: "EMAIL",
                unique: true,
                filter: "\"EMAIL\" IS NOT NULL");
        }
    }
}
