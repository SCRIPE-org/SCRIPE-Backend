using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Phase03_Sprint02_ScheduleAssignments_And_Attendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AttendanceRecords",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    CheckInTime = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: true
                    ),
                    CheckOutTime = table.Column<DateTimeOffset>(
                        type: "datetimeoffset",
                        nullable: true
                    ),
                    TotalWorkedHours = table.Column<decimal>(
                        type: "decimal(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: false
                    ),
                    Source = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    WorkScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ShiftTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Timezone = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    ExternalRowKey = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    IsManuallyCorrected = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceRecords_ShiftTemplates_ShiftTemplateId",
                        column: x => x.ShiftTemplateId,
                        principalSchema: "hrms",
                        principalTable: "ShiftTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_AttendanceRecords_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_AttendanceRecords_WorkSchedules_WorkScheduleId",
                        column: x => x.WorkScheduleId,
                        principalSchema: "hrms",
                        principalTable: "WorkSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "StaffScheduleAssignments",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveStartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveEndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffScheduleAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StaffScheduleAssignments_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_StaffScheduleAssignments_WorkSchedules_WorkScheduleId",
                        column: x => x.WorkScheduleId,
                        principalSchema: "hrms",
                        principalTable: "WorkSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "StaffShiftAssignments",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShiftTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    CustomStartTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    CustomEndTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffShiftAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StaffShiftAssignments_ShiftTemplates_ShiftTemplateId",
                        column: x => x.ShiftTemplateId,
                        principalSchema: "hrms",
                        principalTable: "ShiftTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_StaffShiftAssignments_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_ShiftTemplateId",
                schema: "hrms",
                table: "AttendanceRecords",
                column: "ShiftTemplateId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_StaffMemberId",
                schema: "hrms",
                table: "AttendanceRecords",
                column: "StaffMemberId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_TenantId",
                schema: "hrms",
                table: "AttendanceRecords",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_TenantId_Date",
                schema: "hrms",
                table: "AttendanceRecords",
                columns: new[] { "TenantId", "Date" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_TenantId_StaffMemberId_Date",
                schema: "hrms",
                table: "AttendanceRecords",
                columns: new[] { "TenantId", "StaffMemberId", "Date" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_WorkScheduleId",
                schema: "hrms",
                table: "AttendanceRecords",
                column: "WorkScheduleId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffScheduleAssignments_StaffMemberId",
                schema: "hrms",
                table: "StaffScheduleAssignments",
                column: "StaffMemberId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffScheduleAssignments_TenantId",
                schema: "hrms",
                table: "StaffScheduleAssignments",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffScheduleAssignments_TenantId_StaffMemberId",
                schema: "hrms",
                table: "StaffScheduleAssignments",
                columns: new[] { "TenantId", "StaffMemberId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffScheduleAssignments_TenantId_StaffMemberId_EffectiveStartDate",
                schema: "hrms",
                table: "StaffScheduleAssignments",
                columns: new[] { "TenantId", "StaffMemberId", "EffectiveStartDate" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffScheduleAssignments_WorkScheduleId",
                schema: "hrms",
                table: "StaffScheduleAssignments",
                column: "WorkScheduleId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffShiftAssignments_ShiftTemplateId",
                schema: "hrms",
                table: "StaffShiftAssignments",
                column: "ShiftTemplateId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffShiftAssignments_StaffMemberId",
                schema: "hrms",
                table: "StaffShiftAssignments",
                column: "StaffMemberId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffShiftAssignments_TenantId",
                schema: "hrms",
                table: "StaffShiftAssignments",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffShiftAssignments_TenantId_StaffMemberId_Date",
                schema: "hrms",
                table: "StaffShiftAssignments",
                columns: new[] { "TenantId", "StaffMemberId", "Date" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AttendanceRecords", schema: "hrms");

            migrationBuilder.DropTable(name: "StaffScheduleAssignments", schema: "hrms");

            migrationBuilder.DropTable(name: "StaffShiftAssignments", schema: "hrms");
        }
    }
}
