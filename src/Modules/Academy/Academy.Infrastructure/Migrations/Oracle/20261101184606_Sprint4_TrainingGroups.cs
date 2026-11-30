using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Sprint4_TrainingGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrainingGroups",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    MIN_CAPACITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX_CAPACITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ACTIVE_MEMBER_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SCHEDULE_DESCRIPTION_EN = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    SCHEDULE_DESCRIPTION_AR = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(8)",
                        rowVersion: true,
                        nullable: true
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
                    table.PrimaryKey("PK_TrainingGroups", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TrainingGroups_Offerings_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "Offerings",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "GroupCoaches",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ASSIGNED_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    UNASSIGNED_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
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
                    table.PrimaryKey("PK_GroupCoaches", x => x.ID);
                    table.ForeignKey(
                        name: "FK_GroupCoaches_TrainingGroups_GROUP_ID",
                        column: x => x.GROUP_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "TrainingGroups",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "GroupMemberships",
                schema: "ACADEMY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    GROUP_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ENROLLMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ATHLETE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    START_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
                    END_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRANSFER_REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(8)",
                        rowVersion: true,
                        nullable: true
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
                    table.PrimaryKey("PK_GroupMemberships", x => x.ID);
                    table.ForeignKey(
                        name: "FK_GroupMemberships_Athletes_ATHLETE_ID",
                        column: x => x.ATHLETE_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "Athletes",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_GroupMemberships_Enrollments_ENROLLMENT_ID",
                        column: x => x.ENROLLMENT_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "Enrollments",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_GroupMemberships_TrainingGroups_GROUP_ID",
                        column: x => x.GROUP_ID,
                        principalSchema: "ACADEMY",
                        principalTable: "TrainingGroups",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_GROUP_ID",
                schema: "ACADEMY",
                table: "GroupCoaches",
                column: "GROUP_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_TENANT_ID_GROUP_ID",
                schema: "ACADEMY",
                table: "GroupCoaches",
                columns: new[] { "TENANT_ID", "GROUP_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_TENANT_ID_STAFF_MEMBER_ID",
                schema: "ACADEMY",
                table: "GroupCoaches",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_ATHLETE_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                column: "ATHLETE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_ENROLLMENT_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                column: "ENROLLMENT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_GROUP_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                column: "GROUP_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TENANT_ID_ATHLETE_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                columns: new[] { "TENANT_ID", "ATHLETE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TENANT_ID_ENROLLMENT_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                columns: new[] { "TENANT_ID", "ENROLLMENT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TENANT_ID_GROUP_ID",
                schema: "ACADEMY",
                table: "GroupMemberships",
                columns: new[] { "TENANT_ID", "GROUP_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TENANT_ID_STATUS",
                schema: "ACADEMY",
                table: "GroupMemberships",
                columns: new[] { "TENANT_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_OFFERING_ID",
                schema: "ACADEMY",
                table: "TrainingGroups",
                column: "OFFERING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_TENANT_ID_OFFERING_ID",
                schema: "ACADEMY",
                table: "TrainingGroups",
                columns: new[] { "TENANT_ID", "OFFERING_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_TENANT_ID_STATUS",
                schema: "ACADEMY",
                table: "TrainingGroups",
                columns: new[] { "TENANT_ID", "STATUS" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "GroupCoaches", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "GroupMemberships", schema: "ACADEMY");

            migrationBuilder.DropTable(name: "TrainingGroups", schema: "ACADEMY");
        }
    }
}
