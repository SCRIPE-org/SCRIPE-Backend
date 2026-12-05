using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Phase03_Sprint02_ScheduleAssignments_And_Attendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "attendance_records",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    check_in_time = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    check_out_time = table.Column<DateTimeOffset>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    total_worked_hours = table.Column<decimal>(
                        type: "numeric(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    source = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    work_schedule_id = table.Column<Guid>(type: "uuid", nullable: true),
                    shift_template_id = table.Column<Guid>(type: "uuid", nullable: true),
                    timezone = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    external_row_key = table.Column<string>(
                        type: "character varying(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    is_manually_corrected = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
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
                    table.PrimaryKey("PK_attendance_records", x => x.id);
                    table.ForeignKey(
                        name: "FK_attendance_records_shift_templates_shift_template_id",
                        column: x => x.shift_template_id,
                        principalSchema: "hrms",
                        principalTable: "shift_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_attendance_records_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_attendance_records_work_schedules_work_schedule_id",
                        column: x => x.work_schedule_id,
                        principalSchema: "hrms",
                        principalTable: "work_schedules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "staff_schedule_assignments",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    work_schedule_id = table.Column<Guid>(type: "uuid", nullable: false),
                    effective_start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    effective_end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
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
                    table.PrimaryKey("PK_staff_schedule_assignments", x => x.id);
                    table.ForeignKey(
                        name: "FK_staff_schedule_assignments_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_staff_schedule_assignments_work_schedules_work_schedule_id",
                        column: x => x.work_schedule_id,
                        principalSchema: "hrms",
                        principalTable: "work_schedules",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "staff_shift_assignments",
                schema: "hrms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shift_template_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    custom_start_time = table.Column<TimeOnly>(
                        type: "time without time zone",
                        nullable: true
                    ),
                    custom_end_time = table.Column<TimeOnly>(
                        type: "time without time zone",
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
                        type: "character varying(1000)",
                        maxLength: 1000,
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
                    table.PrimaryKey("PK_staff_shift_assignments", x => x.id);
                    table.ForeignKey(
                        name: "FK_staff_shift_assignments_shift_templates_shift_template_id",
                        column: x => x.shift_template_id,
                        principalSchema: "hrms",
                        principalTable: "shift_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_staff_shift_assignments_staff_members_staff_member_id",
                        column: x => x.staff_member_id,
                        principalSchema: "hrms",
                        principalTable: "staff_members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_shift_template_id",
                schema: "hrms",
                table: "attendance_records",
                column: "shift_template_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_staff_member_id",
                schema: "hrms",
                table: "attendance_records",
                column: "staff_member_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_tenant_id",
                schema: "hrms",
                table: "attendance_records",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_tenant_id_date",
                schema: "hrms",
                table: "attendance_records",
                columns: new[] { "tenant_id", "date" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_tenant_id_staff_member_id_date",
                schema: "hrms",
                table: "attendance_records",
                columns: new[] { "tenant_id", "staff_member_id", "date" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_attendance_records_work_schedule_id",
                schema: "hrms",
                table: "attendance_records",
                column: "work_schedule_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_schedule_assignments_staff_member_id",
                schema: "hrms",
                table: "staff_schedule_assignments",
                column: "staff_member_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_schedule_assignments_tenant_id",
                schema: "hrms",
                table: "staff_schedule_assignments",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_schedule_assignments_tenant_id_staff_member_id",
                schema: "hrms",
                table: "staff_schedule_assignments",
                columns: new[] { "tenant_id", "staff_member_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_schedule_assignments_tenant_id_staff_member_id_effect~",
                schema: "hrms",
                table: "staff_schedule_assignments",
                columns: new[] { "tenant_id", "staff_member_id", "effective_start_date" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_schedule_assignments_work_schedule_id",
                schema: "hrms",
                table: "staff_schedule_assignments",
                column: "work_schedule_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_assignments_shift_template_id",
                schema: "hrms",
                table: "staff_shift_assignments",
                column: "shift_template_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_assignments_staff_member_id",
                schema: "hrms",
                table: "staff_shift_assignments",
                column: "staff_member_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_assignments_tenant_id",
                schema: "hrms",
                table: "staff_shift_assignments",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_staff_shift_assignments_tenant_id_staff_member_id_date",
                schema: "hrms",
                table: "staff_shift_assignments",
                columns: new[] { "tenant_id", "staff_member_id", "date" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "attendance_records", schema: "hrms");

            migrationBuilder.DropTable(name: "staff_schedule_assignments", schema: "hrms");

            migrationBuilder.DropTable(name: "staff_shift_assignments", schema: "hrms");
        }
    }
}
