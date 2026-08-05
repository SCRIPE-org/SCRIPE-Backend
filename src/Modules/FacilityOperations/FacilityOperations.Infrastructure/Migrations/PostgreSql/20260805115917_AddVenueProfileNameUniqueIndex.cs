using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FacilityOperations.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddVenueProfileNameUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_venue_profiles_tenant_id_name",
                table: "venue_profiles",
                columns: new[] { "tenant_id", "name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_venue_profiles_tenant_id_name",
                table: "venue_profiles");
        }
    }
}
