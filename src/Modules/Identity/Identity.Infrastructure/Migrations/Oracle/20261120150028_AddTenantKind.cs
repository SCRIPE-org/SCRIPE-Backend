using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTenantKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "KIND",
                schema: "IDENTITY",
                table: "TENANTS",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Customer"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_KIND",
                schema: "IDENTITY",
                table: "TENANTS",
                column: "KIND"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                BEGIN
                    EXECUTE IMMEDIATE 'DROP TRIGGER "IDENTITY"."TR_GUARDIAN_TENANT_UPDATE"';
                EXCEPTION
                    WHEN OTHERS THEN
                        IF SQLCODE != -4080 THEN RAISE; END IF;
                END;
                """
            );
            migrationBuilder.Sql(
                """
                BEGIN
                    EXECUTE IMMEDIATE 'DROP TRIGGER "IDENTITY"."TR_GUARDIAN_TENANT_DELETE"';
                EXCEPTION
                    WHEN OTHERS THEN
                        IF SQLCODE != -4080 THEN RAISE; END IF;
                END;
                """
            );

            migrationBuilder.DropIndex(
                name: "IX_TENANTS_KIND",
                schema: "IDENTITY",
                table: "TENANTS"
            );

            migrationBuilder.DropColumn(name: "KIND", schema: "IDENTITY", table: "TENANTS");
        }
    }
}
