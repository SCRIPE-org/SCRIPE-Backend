using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportsCore.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Initial_SportsCore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "sportscore");

            migrationBuilder.CreateTable(
                name: "AthleteProfiles",
                schema: "sportscore",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AthleteProfiles", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "Disciplines",
                schema: "sportscore",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sport_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    name_en = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    name_ar = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    description_en = table.Column<string>(type: "text", nullable: true),
                    description_ar = table.Column<string>(type: "text", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Disciplines", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "sportscore",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    handler_name = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_messages", x => new { x.event_id, x.handler_name });
                }
            );

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "sportscore",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    content = table.Column<string>(type: "text", nullable: false),
                    occurred_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "Sports",
                schema: "sportscore",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    name_en = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    name_ar = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    description_en = table.Column<string>(type: "text", nullable: true),
                    description_ar = table.Column<string>(type: "text", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sports", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "AthleteSportParticipations",
                schema: "sportscore",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    athlete_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sport_id = table.Column<Guid>(type: "uuid", nullable: false),
                    discipline_id = table.Column<Guid>(type: "uuid", nullable: true),
                    skill_level = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    joined_date = table.Column<DateOnly>(type: "date", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AthleteSportParticipations", x => x.id);
                    table.ForeignKey(
                        name: "FK_AthleteSportParticipations_AthleteProfiles_athlete_profile_~",
                        column: x => x.athlete_profile_id,
                        principalSchema: "sportscore",
                        principalTable: "AthleteProfiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_AthleteSportParticipations_Disciplines_discipline_id",
                        column: x => x.discipline_id,
                        principalSchema: "sportscore",
                        principalTable: "Disciplines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_AthleteSportParticipations_Sports_sport_id",
                        column: x => x.sport_id,
                        principalSchema: "sportscore",
                        principalTable: "Sports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CoachSportProfiles",
                schema: "sportscore",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sport_id = table.Column<Guid>(type: "uuid", nullable: false),
                    discipline_id = table.Column<Guid>(type: "uuid", nullable: true),
                    qualification_level = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    license_number = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    license_expiry_date = table.Column<DateOnly>(type: "date", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoachSportProfiles", x => x.id);
                    table.ForeignKey(
                        name: "FK_CoachSportProfiles_Disciplines_discipline_id",
                        column: x => x.discipline_id,
                        principalSchema: "sportscore",
                        principalTable: "Disciplines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_CoachSportProfiles_Sports_sport_id",
                        column: x => x.sport_id,
                        principalSchema: "sportscore",
                        principalTable: "Sports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AthleteProfiles_tenant_id_party_id",
                schema: "sportscore",
                table: "AthleteProfiles",
                columns: new[] { "tenant_id", "party_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_AthleteSportParticipations_athlete_profile_id_sport_id_disc~",
                schema: "sportscore",
                table: "AthleteSportParticipations",
                columns: new[] { "athlete_profile_id", "sport_id", "discipline_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AthleteSportParticipations_discipline_id",
                schema: "sportscore",
                table: "AthleteSportParticipations",
                column: "discipline_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AthleteSportParticipations_sport_id",
                schema: "sportscore",
                table: "AthleteSportParticipations",
                column: "sport_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CoachSportProfiles_discipline_id",
                schema: "sportscore",
                table: "CoachSportProfiles",
                column: "discipline_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CoachSportProfiles_sport_id",
                schema: "sportscore",
                table: "CoachSportProfiles",
                column: "sport_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CoachSportProfiles_tenant_id_staff_member_id_sport_id",
                schema: "sportscore",
                table: "CoachSportProfiles",
                columns: new[] { "tenant_id", "staff_member_id", "sport_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Disciplines_sport_id_code",
                schema: "sportscore",
                table: "Disciplines",
                columns: new[] { "sport_id", "code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_sportscore_InboxMessages_ProcessedOn",
                schema: "sportscore",
                table: "inbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_sportscore_OutboxMessages_ProcessedOn",
                schema: "sportscore",
                table: "outbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Sports_code",
                schema: "sportscore",
                table: "Sports",
                column: "code",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AthleteSportParticipations", schema: "sportscore");

            migrationBuilder.DropTable(name: "CoachSportProfiles", schema: "sportscore");

            migrationBuilder.DropTable(name: "inbox_messages", schema: "sportscore");

            migrationBuilder.DropTable(name: "outbox_messages", schema: "sportscore");

            migrationBuilder.DropTable(name: "AthleteProfiles", schema: "sportscore");

            migrationBuilder.DropTable(name: "Disciplines", schema: "sportscore");

            migrationBuilder.DropTable(name: "Sports", schema: "sportscore");
        }
    }
}
