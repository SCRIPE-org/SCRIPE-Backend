using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class RemoveUniqueIndexFromExternalLogins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_external_logins_provider_name_provider_key",
                table: "external_logins");

            migrationBuilder.CreateIndex(
                name: "IX_external_logins_provider_name_provider_key",
                table: "external_logins",
                columns: new[] { "provider_name", "provider_key" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_external_logins_provider_name_provider_key",
                table: "external_logins");

            migrationBuilder.CreateIndex(
                name: "IX_external_logins_provider_name_provider_key",
                table: "external_logins",
                columns: new[] { "provider_name", "provider_key" },
                unique: true);
        }
    }
}
