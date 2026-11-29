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
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "description",
                schema: "organizationcore",
                table: "departments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "name_ar",
                schema: "organizationcore",
                table: "departments",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "name_en",
                schema: "organizationcore",
                table: "departments",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                UPDATE organizationcore.departments
                SET
                    name_en = COALESCE(NULLIF(BTRIM(name_en), ''), name),
                    name_ar = COALESCE(
                        NULLIF(BTRIM(name_ar), ''),
                        CASE
                            WHEN name = 'First Team & Elite Academy' THEN 'الفريق الأول والأكاديمية النخبوية'
                            ELSE name
                        END),
                    code = COALESCE(
                        NULLIF(BTRIM(code), ''),
                        CASE
                            WHEN id = '609d68e6-3935-49f4-b524-6e8f5f1ff8d3' THEN 'DEPT-FTEA'
                            ELSE 'DEPT-' || UPPER(LEFT(REPLACE(id::text, '-', ''), 8))
                        END)
                WHERE code = '' OR name_en = '' OR name_ar = '';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_departments_tenant_id_code",
                schema: "organizationcore",
                table: "departments",
                columns: new[] { "tenant_id", "code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_departments_tenant_id_code",
                schema: "organizationcore",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "code",
                schema: "organizationcore",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "description",
                schema: "organizationcore",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "name_ar",
                schema: "organizationcore",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "name_en",
                schema: "organizationcore",
                table: "departments");
        }
    }
}
