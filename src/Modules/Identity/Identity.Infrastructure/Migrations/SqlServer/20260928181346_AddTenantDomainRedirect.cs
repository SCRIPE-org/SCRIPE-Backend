using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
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
                name: "RedirectStatusCode",
                table: "TenantDomain",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RedirectTo",
                table: "TenantDomain",
                type: "nvarchar(253)",
                maxLength: 253,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RedirectStatusCode",
                table: "TenantDomain");

            migrationBuilder.DropColumn(
                name: "RedirectTo",
                table: "TenantDomain");
        }
    }
}
