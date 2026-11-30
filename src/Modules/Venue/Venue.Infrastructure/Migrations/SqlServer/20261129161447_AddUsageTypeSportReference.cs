using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddUsageTypeSportReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SportId",
                schema: "venue",
                table: "FacilityResourceUsageType",
                type: "uniqueidentifier",
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SportId",
                schema: "venue",
                table: "FacilityResourceUsageType"
            );
        }
    }
}
