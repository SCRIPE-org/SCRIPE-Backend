using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RemoveUniqueIndexFromExternalLogins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EXTERNALLOGINS_PROVIDERNAME_PROVIDERKEY",
                table: "EXTERNALLOGINS");

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNALLOGINS_PROVIDERNAME_PROVIDERKEY",
                table: "EXTERNALLOGINS",
                columns: new[] { "PROVIDERNAME", "PROVIDERKEY" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EXTERNALLOGINS_PROVIDERNAME_PROVIDERKEY",
                table: "EXTERNALLOGINS");

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNALLOGINS_PROVIDERNAME_PROVIDERKEY",
                table: "EXTERNALLOGINS",
                columns: new[] { "PROVIDERNAME", "PROVIDERKEY" },
                unique: true);
        }
    }
}
