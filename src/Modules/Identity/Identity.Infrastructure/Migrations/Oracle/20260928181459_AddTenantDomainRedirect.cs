using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddTenantDomainRedirect type.
    /// </summary>
    public partial class AddTenantDomainRedirect : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "REDIRECT_STATUS_CODE",
                table: "TENANT_DOMAIN",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REDIRECT_TO",
                table: "TENANT_DOMAIN",
                type: "VARCHAR2(253)",
                maxLength: 253,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "REDIRECT_STATUS_CODE",
                table: "TENANT_DOMAIN");

            migrationBuilder.DropColumn(
                name: "REDIRECT_TO",
                table: "TENANT_DOMAIN");
        }
    }
}
