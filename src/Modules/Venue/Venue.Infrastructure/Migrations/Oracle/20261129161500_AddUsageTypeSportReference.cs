using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddUsageTypeSportReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "S_P_O_R_T__I_D",
                schema: "VENUE",
                table: "FacilityResourceUsageType",
                type: "RAW(16)",
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "S_P_O_R_T__I_D",
                schema: "VENUE",
                table: "FacilityResourceUsageType"
            );
        }
    }
}
