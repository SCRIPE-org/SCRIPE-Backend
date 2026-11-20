using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddTenantKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "kind",
                schema: "identity",
                table: "tenants",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Customer"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tenants_kind",
                schema: "identity",
                table: "tenants",
                column: "kind"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "DROP TRIGGER IF EXISTS tr_guardian_tenant_update ON \"identity\".\"tenants\";"
            );
            migrationBuilder.Sql(
                "DROP TRIGGER IF EXISTS tr_guardian_tenant_delete ON \"identity\".\"tenants\";"
            );

            migrationBuilder.DropIndex(
                name: "IX_tenants_kind",
                schema: "identity",
                table: "tenants"
            );

            migrationBuilder.DropColumn(name: "kind", schema: "identity", table: "tenants");
        }
    }
}
