using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddTenantKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Kind",
                schema: "identity",
                table: "Tenants",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Customer"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Tenants_Kind",
                schema: "identity",
                table: "Tenants",
                column: "Kind"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "IF OBJECT_ID(N'[identity].[TR_GUARDIAN_TENANT_UPDATE]', N'TR') IS NOT NULL DROP TRIGGER [identity].[TR_GUARDIAN_TENANT_UPDATE];"
            );
            migrationBuilder.Sql(
                "IF OBJECT_ID(N'[identity].[TR_GUARDIAN_TENANT_DELETE]', N'TR') IS NOT NULL DROP TRIGGER [identity].[TR_GUARDIAN_TENANT_DELETE];"
            );

            migrationBuilder.DropIndex(
                name: "IX_Tenants_Kind",
                schema: "identity",
                table: "Tenants"
            );

            migrationBuilder.DropColumn(name: "Kind", schema: "identity", table: "Tenants");
        }
    }
}
