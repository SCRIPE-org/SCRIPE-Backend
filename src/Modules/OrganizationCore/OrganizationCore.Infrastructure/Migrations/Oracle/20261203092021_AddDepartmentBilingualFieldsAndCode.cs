using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddDepartmentBilingualFieldsAndCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CODE",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "DESCRIPTION",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "NAME_AR",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "NAME_EN",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.CreateIndex(
                name: "IX_DEPARTMENTS_TENANT_ID_CODE",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DEPARTMENTS_TENANT_ID_CODE",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS"
            );

            migrationBuilder.DropColumn(
                name: "CODE",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS"
            );

            migrationBuilder.DropColumn(
                name: "DESCRIPTION",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS"
            );

            migrationBuilder.DropColumn(
                name: "NAME_AR",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS"
            );

            migrationBuilder.DropColumn(
                name: "NAME_EN",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS"
            );
        }
    }
}
