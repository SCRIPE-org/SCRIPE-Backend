using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Sprint4_TrainingGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrainingGroups",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    min_capacity = table.Column<int>(type: "integer", nullable: false),
                    max_capacity = table.Column<int>(type: "integer", nullable: false),
                    active_member_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    schedule_description_en = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    schedule_description_ar = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    row_version = table.Column<byte[]>(
                        type: "bytea",
                        rowVersion: true,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_TrainingGroups", x => x.id);
                    table.ForeignKey(
                        name: "FK_TrainingGroups_Offerings_offering_id",
                        column: x => x.offering_id,
                        principalSchema: "academy",
                        principalTable: "Offerings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "GroupCoaches",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<int>(type: "integer", nullable: false),
                    assigned_date = table.Column<DateOnly>(type: "date", nullable: false),
                    unassigned_date = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_GroupCoaches", x => x.id);
                    table.ForeignKey(
                        name: "FK_GroupCoaches_TrainingGroups_group_id",
                        column: x => x.group_id,
                        principalSchema: "academy",
                        principalTable: "TrainingGroups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "GroupMemberships",
                schema: "academy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enrollment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    athlete_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    transfer_reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    row_version = table.Column<byte[]>(
                        type: "bytea",
                        rowVersion: true,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_GroupMemberships", x => x.id);
                    table.ForeignKey(
                        name: "FK_GroupMemberships_Athletes_athlete_id",
                        column: x => x.athlete_id,
                        principalSchema: "academy",
                        principalTable: "Athletes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_GroupMemberships_Enrollments_enrollment_id",
                        column: x => x.enrollment_id,
                        principalSchema: "academy",
                        principalTable: "Enrollments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_GroupMemberships_TrainingGroups_group_id",
                        column: x => x.group_id,
                        principalSchema: "academy",
                        principalTable: "TrainingGroups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_group_id",
                schema: "academy",
                table: "GroupCoaches",
                column: "group_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_tenant_id_group_id",
                schema: "academy",
                table: "GroupCoaches",
                columns: new[] { "tenant_id", "group_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_tenant_id_staff_member_id",
                schema: "academy",
                table: "GroupCoaches",
                columns: new[] { "tenant_id", "staff_member_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_athlete_id",
                schema: "academy",
                table: "GroupMemberships",
                column: "athlete_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_enrollment_id",
                schema: "academy",
                table: "GroupMemberships",
                column: "enrollment_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_group_id",
                schema: "academy",
                table: "GroupMemberships",
                column: "group_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_tenant_id_athlete_id",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "tenant_id", "athlete_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_tenant_id_enrollment_id",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "tenant_id", "enrollment_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_tenant_id_group_id",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "tenant_id", "group_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_tenant_id_status",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "tenant_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_offering_id",
                schema: "academy",
                table: "TrainingGroups",
                column: "offering_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_tenant_id_offering_id",
                schema: "academy",
                table: "TrainingGroups",
                columns: new[] { "tenant_id", "offering_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_tenant_id_status",
                schema: "academy",
                table: "TrainingGroups",
                columns: new[] { "tenant_id", "status" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "GroupCoaches", schema: "academy");

            migrationBuilder.DropTable(name: "GroupMemberships", schema: "academy");

            migrationBuilder.DropTable(name: "TrainingGroups", schema: "academy");
        }
    }
}
