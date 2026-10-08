using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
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
                name: "redirect_status_code",
                table: "tenant_domain",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "redirect_to",
                table: "tenant_domain",
                type: "character varying(253)",
                maxLength: 253,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "redirect_status_code",
                table: "tenant_domain");

            migrationBuilder.DropColumn(
                name: "redirect_to",
                table: "tenant_domain");
        }
    }
}
