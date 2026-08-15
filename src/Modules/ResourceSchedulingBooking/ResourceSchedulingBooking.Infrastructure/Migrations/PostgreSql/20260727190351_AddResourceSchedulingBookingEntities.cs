using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.PostgreSql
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
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    facility_resource_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    parent_schedulable_resource_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_composite = table.Column<bool>(type: "boolean", nullable: false),
                    named_unit_label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    unit_count = table.Column<int>(type: "integer", nullable: false),
                    Capacity_AllocationMode = table.Column<int>(type: "integer", nullable: true),
                    Capacity_MaxConcurrentUsage = table.Column<int>(type: "integer", nullable: true),
                    Capacity_OverbookingAllowed = table.Column<bool>(type: "boolean", nullable: true),
                    publication_status = table.Column<int>(type: "integer", nullable: false),
                    published_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    archived_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchedulableResources", x => x.id);
                    table.ForeignKey(
                        name: "FK_SchedulableResources_SchedulableResources_parent_schedulabl~",
                        column: x => x.parent_schedulable_resource_id,
                        principalTable: "SchedulableResources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_facility_resource_profile_id",
                table: "SchedulableResources",
                column: "facility_resource_profile_id");

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_parent_schedulable_resource_id",
                table: "SchedulableResources",
                column: "parent_schedulable_resource_id");

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_tenant_id",
                table: "SchedulableResources",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SchedulableResources");
        }
    }
}
