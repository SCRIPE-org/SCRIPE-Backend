using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FacilityOperations.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddFacilityOperationsEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VenueProfiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    site_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_VenueProfiles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "Facilities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    venue_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_Facilities", x => x.id);
                    table.ForeignKey(
                        name: "FK_Facilities_VenueProfiles_venue_profile_id",
                        column: x => x.venue_profile_id,
                        principalTable: "VenueProfiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FacilityResourceProfiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    resource_kind_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    OperatingPolicy_TimeZoneId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    OperatingPolicy_Days = table.Column<int>(type: "integer", nullable: true),
                    OperatingPolicy_OpensAt = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    OperatingPolicy_ClosesAt = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    OperatingPolicy_SetupBufferMinutes = table.Column<int>(type: "integer", nullable: true),
                    OperatingPolicy_CleanupBufferMinutes = table.Column<int>(type: "integer", nullable: true),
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
                    table.PrimaryKey("PK_FacilityResourceProfiles", x => x.id);
                    table.ForeignKey(
                        name: "FK_FacilityResourceProfiles_Facilities_facility_id",
                        column: x => x.facility_id,
                        principalTable: "Facilities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FacilityResourceUsageTypes",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    facility_resource_profile_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacilityResourceUsageTypes", x => x.id);
                    table.ForeignKey(
                        name: "FK_FacilityResourceUsageTypes_FacilityResourceProfiles_facilit~",
                        column: x => x.facility_resource_profile_id,
                        principalTable: "FacilityResourceProfiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Facilities_tenant_id",
                table: "Facilities",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_Facilities_venue_profile_id_code",
                table: "Facilities",
                columns: new[] { "venue_profile_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceProfiles_facility_id_code",
                table: "FacilityResourceProfiles",
                columns: new[] { "facility_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceProfiles_tenant_id",
                table: "FacilityResourceProfiles",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceUsageTypes_facility_resource_profile_id_code",
                table: "FacilityResourceUsageTypes",
                columns: new[] { "facility_resource_profile_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_site_id",
                table: "VenueProfiles",
                column: "site_id");

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_tenant_id",
                table: "VenueProfiles",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_tenant_id_code",
                table: "VenueProfiles",
                columns: new[] { "tenant_id", "code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FacilityResourceUsageTypes");

            migrationBuilder.DropTable(
                name: "FacilityResourceProfiles");

            migrationBuilder.DropTable(
                name: "Facilities");

            migrationBuilder.DropTable(
                name: "VenueProfiles");
        }
    }
}
