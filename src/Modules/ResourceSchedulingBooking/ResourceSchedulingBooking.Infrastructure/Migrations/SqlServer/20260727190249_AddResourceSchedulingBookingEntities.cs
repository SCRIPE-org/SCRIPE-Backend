using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddResourceSchedulingBookingEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SchedulableResources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FacilityResourceProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ParentSchedulableResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsComposite = table.Column<bool>(type: "bit", nullable: false),
                    NamedUnitLabel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UnitCount = table.Column<int>(type: "int", nullable: false),
                    Capacity_AllocationMode = table.Column<int>(type: "int", nullable: true),
                    Capacity_MaxConcurrentUsage = table.Column<int>(type: "int", nullable: true),
                    Capacity_OverbookingAllowed = table.Column<bool>(type: "bit", nullable: true),
                    PublicationStatus = table.Column<int>(type: "int", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ArchivedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchedulableResources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SchedulableResources_SchedulableResources_ParentSchedulableResourceId",
                        column: x => x.ParentSchedulableResourceId,
                        principalTable: "SchedulableResources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_FacilityResourceProfileId",
                table: "SchedulableResources",
                column: "FacilityResourceProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_ParentSchedulableResourceId",
                table: "SchedulableResources",
                column: "ParentSchedulableResourceId");

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_TenantId",
                table: "SchedulableResources",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SchedulableResources");
        }
    }
}
