using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddDepartmentBilingualFieldsAndCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "code",
                schema: "organizationcore",
                table: "departments",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "description",
                schema: "organizationcore",
                table: "departments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "name_ar",
                schema: "organizationcore",
                table: "departments",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<string>(
                name: "name_en",
                schema: "organizationcore",
                table: "departments",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.CreateIndex(
                name: "IX_departments_tenant_id_code",
                schema: "organizationcore",
                table: "departments",
                columns: new[] { "tenant_id", "code" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_departments_tenant_id_code",
                schema: "organizationcore",
                table: "departments"
            );

            migrationBuilder.DropColumn(
                name: "code",
                schema: "organizationcore",
                table: "departments"
            );

            migrationBuilder.DropColumn(
                name: "description",
                schema: "organizationcore",
                table: "departments"
            );

            migrationBuilder.DropColumn(
                name: "name_ar",
                schema: "organizationcore",
                table: "departments"
            );

            migrationBuilder.DropColumn(
                name: "name_en",
                schema: "organizationcore",
                table: "departments"
            );
        }
    }
}
