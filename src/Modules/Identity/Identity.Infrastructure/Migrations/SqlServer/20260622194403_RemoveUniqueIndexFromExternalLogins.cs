using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class RemoveUniqueIndexFromExternalLogins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ExternalLogins_ProviderName_ProviderKey",
                table: "ExternalLogins");

            migrationBuilder.CreateIndex(
                name: "IX_ExternalLogins_ProviderName_ProviderKey",
                table: "ExternalLogins",
                columns: new[] { "ProviderName", "ProviderKey" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ExternalLogins_ProviderName_ProviderKey",
                table: "ExternalLogins");

            migrationBuilder.CreateIndex(
                name: "IX_ExternalLogins_ProviderName_ProviderKey",
                table: "ExternalLogins",
                columns: new[] { "ProviderName", "ProviderKey" },
                unique: true);
        }
    }
}
