using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FacilityOperations.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddVenueProfileNameUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_TenantId_Name",
                table: "VenueProfiles",
                columns: new[] { "TenantId", "Name" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VenueProfiles_TenantId_Name",
                table: "VenueProfiles");
        }
    }
}
