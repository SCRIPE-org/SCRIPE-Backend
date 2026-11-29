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
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DESCRIPTION",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NAME_AR",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NAME_EN",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "ORGANIZATIONCORE"."DEPARTMENTS"
                SET
                    "NAME_EN" = COALESCE(NULLIF(TRIM("NAME_EN"), ''), "NAME"),
                    "NAME_AR" = COALESCE(
                        NULLIF(TRIM("NAME_AR"), ''),
                        CASE
                            WHEN "NAME" = 'First Team & Elite Academy' THEN N'الفريق الأول والأكاديمية النخبوية'
                            ELSE "NAME"
                        END),
                    "CODE" = COALESCE(
                        NULLIF(TRIM("CODE"), ''),
                        'DEPT-' || SUBSTR(UPPER(RAWTOHEX("ID")), 1, 8))
                WHERE "CODE" IS NULL OR TRIM("CODE") IS NULL
                   OR "NAME_EN" IS NULL OR TRIM("NAME_EN") IS NULL
                   OR "NAME_AR" IS NULL OR TRIM("NAME_AR") IS NULL
                """);

            migrationBuilder.AlterColumn<string>(
                name: "CODE",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NAME_AR",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NAME_EN",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_DEPARTMENTS_TENANT_ID_CODE",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DEPARTMENTS_TENANT_ID_CODE",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS");

            migrationBuilder.DropColumn(
                name: "CODE",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS");

            migrationBuilder.DropColumn(
                name: "DESCRIPTION",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS");

            migrationBuilder.DropColumn(
                name: "NAME_AR",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS");

            migrationBuilder.DropColumn(
                name: "NAME_EN",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS");
        }
    }
}
