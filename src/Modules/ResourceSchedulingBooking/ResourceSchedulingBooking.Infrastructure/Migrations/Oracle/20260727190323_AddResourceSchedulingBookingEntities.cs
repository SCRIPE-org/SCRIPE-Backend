using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.Oracle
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
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FACILITYRESOURCEPROFILEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    PARENTSCHEDULABLERESOURCEID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISCOMPOSITE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    NAMEDUNITLABEL = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    UNITCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Capacity_AllocationMode = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    Capacity_MaxConcurrentUsage = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    Capacity_OverbookingAllowed = table.Column<bool>(type: "NUMBER(1)", nullable: true),
                    PUBLICATIONSTATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PUBLISHEDATUTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ARCHIVEDATUTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_SchedulableResources", x => x.ID);
                    table.ForeignKey(
                        name: "FK_SchedulableResources_SchedulableResources_PARENTSCHEDULABLERESOURCEID",
                        column: x => x.PARENTSCHEDULABLERESOURCEID,
                        principalTable: "SchedulableResources",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_FACILITYRESOURCEPROFILEID",
                table: "SchedulableResources",
                column: "FACILITYRESOURCEPROFILEID");

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_PARENTSCHEDULABLERESOURCEID",
                table: "SchedulableResources",
                column: "PARENTSCHEDULABLERESOURCEID");

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_TENANTID",
                table: "SchedulableResources",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SchedulableResources");
        }
    }
}
