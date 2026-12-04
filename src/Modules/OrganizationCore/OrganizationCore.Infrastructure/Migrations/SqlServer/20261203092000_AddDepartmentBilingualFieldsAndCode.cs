using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddDepartmentBilingualFieldsAndCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Code",
                schema: "organizationcore",
                table: "Departments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "Description",
                schema: "organizationcore",
                table: "Departments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "NameAr",
                schema: "organizationcore",
                table: "Departments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "NameEn",
                schema: "organizationcore",
                table: "Departments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.CreateIndex(
                name: "IX_Departments_TenantId_Code",
                schema: "organizationcore",
                table: "Departments",
                columns: new[] { "TenantId", "Code" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Departments_TenantId_Code",
                schema: "organizationcore",
                table: "Departments"
            );

            migrationBuilder.DropColumn(
                name: "Code",
                schema: "organizationcore",
                table: "Departments"
            );

            migrationBuilder.DropColumn(
                name: "Description",
                schema: "organizationcore",
                table: "Departments"
            );

            migrationBuilder.DropColumn(
                name: "NameAr",
                schema: "organizationcore",
                table: "Departments"
            );

            migrationBuilder.DropColumn(
                name: "NameEn",
                schema: "organizationcore",
                table: "Departments"
            );
        }
    }
}
