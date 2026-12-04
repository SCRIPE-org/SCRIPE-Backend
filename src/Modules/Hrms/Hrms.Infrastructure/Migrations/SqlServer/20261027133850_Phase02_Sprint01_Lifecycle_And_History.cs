using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Phase02_Sprint01_Lifecycle_And_History : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "EndDate",
                schema: "hrms",
                table: "StaffMembers",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "ProbationEndDate",
                schema: "hrms",
                table: "StaffMembers",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ProbationNotes",
                schema: "hrms",
                table: "StaffMembers",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "ProbationOutcome",
                schema: "hrms",
                table: "StaffMembers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "ProbationStartDate",
                schema: "hrms",
                table: "StaffMembers",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "TerminationNotes",
                schema: "hrms",
                table: "StaffMembers",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "TerminationReason",
                schema: "hrms",
                table: "StaffMembers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "EmploymentLifecycleChanges",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangeType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    EffectiveDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Reason = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Notes = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    PreviousSummary = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    NewSummary = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    PreviousHomeBranchId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    NewHomeBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreviousPrimaryDepartmentId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    NewPrimaryDepartmentId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    PreviousJobDefinitionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    NewJobDefinitionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    PreviousJobGradeId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    NewJobGradeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreviousDirectManagerId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    NewDirectManagerId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    PreviousEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NewEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmploymentLifecycleChanges", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_EmploymentLifecycleChanges_StaffMemberId",
                schema: "hrms",
                table: "EmploymentLifecycleChanges",
                column: "StaffMemberId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EmploymentLifecycleChanges_TenantId",
                schema: "hrms",
                table: "EmploymentLifecycleChanges",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EmploymentLifecycleChanges_TenantId_StaffMemberId_EffectiveDate",
                schema: "hrms",
                table: "EmploymentLifecycleChanges",
                columns: new[] { "TenantId", "StaffMemberId", "EffectiveDate" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "EmploymentLifecycleChanges", schema: "hrms");

            migrationBuilder.DropColumn(name: "EndDate", schema: "hrms", table: "StaffMembers");

            migrationBuilder.DropColumn(
                name: "ProbationEndDate",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropColumn(
                name: "ProbationNotes",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropColumn(
                name: "ProbationOutcome",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropColumn(
                name: "ProbationStartDate",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropColumn(
                name: "TerminationNotes",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropColumn(
                name: "TerminationReason",
                schema: "hrms",
                table: "StaffMembers"
            );
        }
    }
}
