using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAvailabilityAndBookingCore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AVAILABILITY_CALENDARS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TIME_ZONE_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    EFFECTIVE_FROM = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EFFECTIVE_TO = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AVAILABILITY_CALENDARS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AVAILABILITY_CALENDARS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                        column: x => x.RESOURCE_ID,
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AVAILABILITY_EXCEPTIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TIME_ZONE_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    MODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SOURCE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AVAILABILITY_EXCEPTIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AVAILABILITY_EXCEPTIONS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                        column: x => x.RESOURCE_ID,
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BLACKOUTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TIME_ZONE_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    HARD_BLOCK = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BLACKOUTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_BLACKOUTS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                        column: x => x.RESOURCE_ID,
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MAINTENANCE_BLOCKS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TIME_ZONE_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    HARD_BLOCK = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MAINTENANCE_BLOCKS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MAINTENANCE_BLOCKS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                        column: x => x.RESOURCE_ID,
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AVAILABILITY_WINDOWS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AVAILABILITY_CALENDAR_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DAY_OF_WEEK = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    START_LOCAL = table.Column<string>(type: "NVARCHAR2(48)", nullable: false),
                    END_LOCAL = table.Column<string>(type: "NVARCHAR2(48)", nullable: false),
                    CAPACITY_OVERRIDE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AVAILABILITY_WINDOWS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AVAILABILITY_WINDOWS_AVAILABILITY_CALENDARS_AVAILABILITY_CALENDAR_ID",
                        column: x => x.AVAILABILITY_CALENDAR_ID,
                        principalTable: "AVAILABILITY_CALENDARS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AVAILABILITY_WINDOWS_SCHEDULABLE_RESOURCES_RESOURCE_ID",
                        column: x => x.RESOURCE_ID,
                        principalTable: "SCHEDULABLE_RESOURCES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_CALENDARS_RESOURCE_ID_EFFECTIVE_FROM_EFFECTIVE_TO_STATUS",
                table: "AVAILABILITY_CALENDARS",
                columns: new[] { "RESOURCE_ID", "EFFECTIVE_FROM", "EFFECTIVE_TO", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_CALENDARS_TENANT_ID",
                table: "AVAILABILITY_CALENDARS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_RESOURCE_ID",
                table: "AVAILABILITY_EXCEPTIONS",
                column: "RESOURCE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_TENANT_ID",
                table: "AVAILABILITY_EXCEPTIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_EXCEPTIONS_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                table: "AVAILABILITY_EXCEPTIONS",
                columns: new[] { "TENANT_ID", "RESOURCE_ID", "START_UTC", "END_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_WINDOWS_AVAILABILITY_CALENDAR_ID",
                table: "AVAILABILITY_WINDOWS",
                column: "AVAILABILITY_CALENDAR_ID");

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_WINDOWS_RESOURCE_ID",
                table: "AVAILABILITY_WINDOWS",
                column: "RESOURCE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_AVAILABILITY_WINDOWS_TENANT_ID",
                table: "AVAILABILITY_WINDOWS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BLACKOUTS_RESOURCE_ID",
                table: "BLACKOUTS",
                column: "RESOURCE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BLACKOUTS_TENANT_ID",
                table: "BLACKOUTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BLACKOUTS_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                table: "BLACKOUTS",
                columns: new[] { "TENANT_ID", "RESOURCE_ID", "START_UTC", "END_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_MAINTENANCE_BLOCKS_RESOURCE_ID",
                table: "MAINTENANCE_BLOCKS",
                column: "RESOURCE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MAINTENANCE_BLOCKS_TENANT_ID",
                table: "MAINTENANCE_BLOCKS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MAINTENANCE_BLOCKS_TENANT_ID_RESOURCE_ID_START_UTC_END_UTC",
                table: "MAINTENANCE_BLOCKS",
                columns: new[] { "TENANT_ID", "RESOURCE_ID", "START_UTC", "END_UTC" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AVAILABILITY_EXCEPTIONS");

            migrationBuilder.DropTable(
                name: "AVAILABILITY_WINDOWS");

            migrationBuilder.DropTable(
                name: "BLACKOUTS");

            migrationBuilder.DropTable(
                name: "MAINTENANCE_BLOCKS");

            migrationBuilder.DropTable(
                name: "AVAILABILITY_CALENDARS");
        }
    }
}
