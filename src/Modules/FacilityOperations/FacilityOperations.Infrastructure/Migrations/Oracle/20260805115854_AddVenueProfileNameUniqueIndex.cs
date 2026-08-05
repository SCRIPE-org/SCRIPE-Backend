using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FacilityOperations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddVenueProfileNameUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_VENUE_PROFILES_TENANT_ID_NAME",
                table: "VENUE_PROFILES",
                columns: new[] { "TENANT_ID", "NAME" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VENUE_PROFILES_TENANT_ID_NAME",
                table: "VENUE_PROFILES");
        }
    }
}
