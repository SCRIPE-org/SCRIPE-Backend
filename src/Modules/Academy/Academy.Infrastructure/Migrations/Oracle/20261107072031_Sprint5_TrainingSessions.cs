using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Sprint5_TrainingSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrainingSessions",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GROUP_NAME_EN = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    GROUP_NAME_AR = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    OFFERING_NAME_EN = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    OFFERING_NAME_AR = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TIME_ZONE_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    OCCURRENCE_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    OBJECTIVES_EN = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    OBJECTIVES_AR = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    LOCATION_MODE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXTERNAL_LOCATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LOCATION_NAME_EN = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    LOCATION_NAME_AR = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    PARTNER_RESERVATION_REFERENCE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    VENUE_RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CANCELLATION_REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainingSessions", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "TrainingSessionSchedulingFences",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REVISION = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainingSessionSchedulingFences", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "TrainingSessionCoaches",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SESSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FULL_NAME = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    IS_SUBSTITUTE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainingSessionCoaches", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TrainingSessionCoaches_TrainingSessions_SESSION_ID",
                        column: x => x.SESSION_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "TrainingSessions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_SESSION_ID",
                schema: "ACADEMY",
                table: "TrainingSessionCoaches",
                column: "SESSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_TENANT_ID_SESSION_ID",
                schema: "ACADEMY",
                table: "TrainingSessionCoaches",
                columns: new[] { "TENANT_ID", "SESSION_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_TENANT_ID_STAFF_MEMBER_ID_SESSION_ID",
                schema: "ACADEMY",
                table: "TrainingSessionCoaches",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "SESSION_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_TENANT_ID_BRANCH_ID_START_UTC",
                schema: "ACADEMY",
                table: "TrainingSessions",
                columns: new[] { "TENANT_ID", "BRANCH_ID", "START_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_TENANT_ID_GROUP_ID_START_UTC",
                schema: "ACADEMY",
                table: "TrainingSessions",
                columns: new[] { "TENANT_ID", "GROUP_ID", "START_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_TENANT_ID_START_UTC",
                schema: "ACADEMY",
                table: "TrainingSessions",
                columns: new[] { "TENANT_ID", "START_UTC" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "TrainingSessionCoaches", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "TrainingSessionSchedulingFences", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "TrainingSessions", schema: "ACADEMY");
        }
    }
}
