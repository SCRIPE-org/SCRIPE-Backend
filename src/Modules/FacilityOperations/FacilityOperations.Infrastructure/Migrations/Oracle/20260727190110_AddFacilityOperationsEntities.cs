using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FacilityOperations.Infrastructure.Migrations.Oracle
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
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SITEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VenueProfiles", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "Facilities",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    VENUEPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Facilities", x => x.ID);
                    table.ForeignKey(
                        name: "FK_Facilities_VenueProfiles_VENUEPROFILEID",
                        column: x => x.VENUEPROFILEID,
                        principalTable: "VenueProfiles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FacilityResourceProfiles",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FACILITYID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    RESOURCEKINDCODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    OperatingPolicy_TimeZoneId = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    OperatingPolicy_Days = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    OperatingPolicy_OpensAt = table.Column<string>(type: "NVARCHAR2(48)", nullable: true),
                    OperatingPolicy_ClosesAt = table.Column<string>(type: "NVARCHAR2(48)", nullable: true),
                    OperatingPolicy_SetupBufferMinutes = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    OperatingPolicy_CleanupBufferMinutes = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacilityResourceProfiles", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FacilityResourceProfiles_Facilities_FACILITYID",
                        column: x => x.FACILITYID,
                        principalTable: "Facilities",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FacilityResourceUsageTypes",
                columns: table => new
                {
                    ID = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    LABEL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    FACILITYRESOURCEPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacilityResourceUsageTypes", x => x.ID);
                    table.ForeignKey(
                        name: "FK_FacilityResourceUsageTypes_FacilityResourceProfiles_FACILITYRESOURCEPROFILEID",
                        column: x => x.FACILITYRESOURCEPROFILEID,
                        principalTable: "FacilityResourceProfiles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Facilities_TENANTID",
                table: "Facilities",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_Facilities_VENUEPROFILEID_CODE",
                table: "Facilities",
                columns: new[] { "VENUEPROFILEID", "CODE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceProfiles_FACILITYID_CODE",
                table: "FacilityResourceProfiles",
                columns: new[] { "FACILITYID", "CODE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceProfiles_TENANTID",
                table: "FacilityResourceProfiles",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceUsageTypes_FACILITYRESOURCEPROFILEID_CODE",
                table: "FacilityResourceUsageTypes",
                columns: new[] { "FACILITYRESOURCEPROFILEID", "CODE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_SITEID",
                table: "VenueProfiles",
                column: "SITEID");

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_TENANTID",
                table: "VenueProfiles",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_TENANTID_CODE",
                table: "VenueProfiles",
                columns: new[] { "TENANTID", "CODE" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");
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
