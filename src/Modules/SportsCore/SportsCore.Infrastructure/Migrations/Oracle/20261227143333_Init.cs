using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportsCore.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "SPORTSCORE");

            migrationBuilder.CreateTable(
                name: "AthleteProfiles",
                schema: "SPORTSCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_AthleteProfiles", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "Disciplines",
                schema: "SPORTSCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SPORT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(type: "CLOB", maxLength: 50, nullable: false),
                    NAME_EN = table.Column<string>(type: "CLOB", maxLength: 150, nullable: false),
                    NAME_AR = table.Column<string>(type: "CLOB", maxLength: 150, nullable: false),
                    DESCRIPTION_EN = table.Column<string>(type: "CLOB", nullable: true),
                    DESCRIPTION_AR = table.Column<string>(type: "CLOB", nullable: true),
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
                    table.PrimaryKey("PK_Disciplines", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "SPORTSCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    OPERATION = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    KEY_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    PAYLOAD_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    STATUS = table.Column<short>(type: "NUMBER(5)", nullable: false),
                    SNAPSHOT_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    IS_ENCRYPTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LEASE_EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDEMPOTENCY_RECEIPTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "SPORTSCORE",
                columns: table => new
                {
                    EVENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HANDLER_NAME = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX_MESSAGES", x => new { x.EVENT_ID, x.HANDLER_NAME });
                });

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "SPORTSCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CONTENT = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURRED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETRY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR = table.Column<string>(type: "CLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_MESSAGES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "Sports",
                schema: "SPORTSCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(type: "CLOB", maxLength: 50, nullable: false),
                    NAME_EN = table.Column<string>(type: "CLOB", maxLength: 150, nullable: false),
                    NAME_AR = table.Column<string>(type: "CLOB", maxLength: 150, nullable: false),
                    DESCRIPTION_EN = table.Column<string>(type: "CLOB", nullable: true),
                    DESCRIPTION_AR = table.Column<string>(type: "CLOB", nullable: true),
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
                    table.PrimaryKey("PK_Sports", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "AthleteSportParticipations",
                schema: "SPORTSCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ATHLETE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SPORT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DISCIPLINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SKILL_LEVEL = table.Column<string>(type: "CLOB", maxLength: 50, nullable: false),
                    JOINED_DATE = table.Column<DateTime>(type: "DATE", nullable: false),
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
                    table.PrimaryKey("PK_AthleteSportParticipations", x => x.ID);
                    table.ForeignKey(
                        name: "FK_AthleteSportParticipations_AthleteProfiles_ATHLETE_PROFILE_ID",
                        column: x => x.ATHLETE_PROFILE_ID,
                        principalSchema: "SPORTSCORE",
                        principalTable: "AthleteProfiles",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AthleteSportParticipations_Disciplines_DISCIPLINE_ID",
                        column: x => x.DISCIPLINE_ID,
                        principalSchema: "SPORTSCORE",
                        principalTable: "Disciplines",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_AthleteSportParticipations_Sports_SPORT_ID",
                        column: x => x.SPORT_ID,
                        principalSchema: "SPORTSCORE",
                        principalTable: "Sports",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CoachSportProfiles",
                schema: "SPORTSCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SPORT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DISCIPLINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    QUALIFICATION_LEVEL = table.Column<string>(type: "CLOB", maxLength: 100, nullable: true),
                    LICENSE_NUMBER = table.Column<string>(type: "CLOB", maxLength: 100, nullable: true),
                    LICENSE_EXPIRY_DATE = table.Column<DateTime>(type: "DATE", nullable: true),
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
                    table.PrimaryKey("PK_CoachSportProfiles", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CoachSportProfiles_Disciplines_DISCIPLINE_ID",
                        column: x => x.DISCIPLINE_ID,
                        principalSchema: "SPORTSCORE",
                        principalTable: "Disciplines",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_CoachSportProfiles_Sports_SPORT_ID",
                        column: x => x.SPORT_ID,
                        principalSchema: "SPORTSCORE",
                        principalTable: "Sports",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AthleteProfiles_TENANT_ID_CONTACT_ID",
                schema: "SPORTSCORE",
                table: "AthleteProfiles",
                columns: new[] { "TENANT_ID", "CONTACT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AthleteSportParticipations_ATHLETE_PROFILE_ID_SPORT_ID_DISCIPLINE_ID",
                schema: "SPORTSCORE",
                table: "AthleteSportParticipations",
                columns: new[] { "ATHLETE_PROFILE_ID", "SPORT_ID", "DISCIPLINE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_AthleteSportParticipations_DISCIPLINE_ID",
                schema: "SPORTSCORE",
                table: "AthleteSportParticipations",
                column: "DISCIPLINE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_AthleteSportParticipations_SPORT_ID",
                schema: "SPORTSCORE",
                table: "AthleteSportParticipations",
                column: "SPORT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CoachSportProfiles_DISCIPLINE_ID",
                schema: "SPORTSCORE",
                table: "CoachSportProfiles",
                column: "DISCIPLINE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CoachSportProfiles_SPORT_ID",
                schema: "SPORTSCORE",
                table: "CoachSportProfiles",
                column: "SPORT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CoachSportProfiles_TENANT_ID_STAFF_MEMBER_ID_SPORT_ID",
                schema: "SPORTSCORE",
                table: "CoachSportProfiles",
                columns: new[] { "TENANT_ID", "STAFF_MEMBER_ID", "SPORT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_Disciplines_SPORT_ID_CODE",
                schema: "SPORTSCORE",
                table: "Disciplines",
                columns: new[] { "SPORT_ID", "CODE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "SPORTSCORE",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "SPORTSCORE",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SPORTSCORE_InboxMessages_ProcessedOn",
                schema: "SPORTSCORE",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_SPORTSCORE_OutboxMessages_ProcessedOn",
                schema: "SPORTSCORE",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_Sports_CODE",
                schema: "SPORTSCORE",
                table: "Sports",
                column: "CODE",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AthleteSportParticipations",
                schema: "SPORTSCORE");

            migrationBuilder.DropTable(
                name: "CoachSportProfiles",
                schema: "SPORTSCORE");

            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "SPORTSCORE");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "SPORTSCORE");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "SPORTSCORE");

            migrationBuilder.DropTable(
                name: "AthleteProfiles",
                schema: "SPORTSCORE");

            migrationBuilder.DropTable(
                name: "Disciplines",
                schema: "SPORTSCORE");

            migrationBuilder.DropTable(
                name: "Sports",
                schema: "SPORTSCORE");
        }
    }
}
