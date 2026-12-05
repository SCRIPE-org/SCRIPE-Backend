using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddRecruitmentAndIndexConvergence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LeaveBalanceMovements_TenantId_IdempotencyKey",
                schema: "hrms",
                table: "LeaveBalanceMovements"
            );

            migrationBuilder.CreateTable(
                name: "Candidates",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CandidateCode = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    FullName = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    Email = table.Column<string>(
                        type: "nvarchar(320)",
                        maxLength: 320,
                        nullable: true
                    ),
                    Phone = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    JobDefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AppliedJobTitle = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    JobGradeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IntendedBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IntendedDepartmentId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ApplicationDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Source = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    DecisionReason = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ConvertedStaffMemberId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ConvertedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConvertedByUserId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    RowVersion = table.Column<byte[]>(
                        type: "varbinary(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Candidates", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "CandidateActivities",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CandidateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActivityType = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    PreviousStatus = table.Column<int>(type: "int", nullable: true),
                    NewStatus = table.Column<int>(type: "int", nullable: true),
                    Summary = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Details = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    PerformedByUserId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    PerformedByName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_CandidateActivities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CandidateActivities_Candidates_CandidateId",
                        column: x => x.CandidateId,
                        principalSchema: "hrms",
                        principalTable: "Candidates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CandidateDocuments",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CandidateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentType = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DocumentMediaId = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    FileName = table.Column<string>(
                        type: "nvarchar(260)",
                        maxLength: 260,
                        nullable: false
                    ),
                    FileSize = table.Column<long>(type: "bigint", nullable: true),
                    MimeType = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_CandidateDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CandidateDocuments_Candidates_CandidateId",
                        column: x => x.CandidateId,
                        principalSchema: "hrms",
                        principalTable: "Candidates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CandidateInterviews",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CandidateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoundNumber = table.Column<int>(type: "int", nullable: false),
                    InterviewType = table.Column<int>(type: "int", nullable: false),
                    ScheduledStartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ScheduledEndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    InterviewerStaffMemberId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    InterviewerName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    LocationOrLink = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Score = table.Column<int>(type: "int", nullable: true),
                    Recommendation = table.Column<int>(type: "int", nullable: false),
                    EvaluationSummary = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    RescheduledFromUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RescheduleReason = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CancellationReason = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CandidateInterviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CandidateInterviews_Candidates_CandidateId",
                        column: x => x.CandidateId,
                        principalSchema: "hrms",
                        principalTable: "Candidates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LeaveBalanceMovements_TenantId_IdempotencyKey",
                schema: "hrms",
                table: "LeaveBalanceMovements",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CandidateActivities_CandidateId",
                schema: "hrms",
                table: "CandidateActivities",
                column: "CandidateId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CandidateActivities_TenantId",
                schema: "hrms",
                table: "CandidateActivities",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CandidateActivities_TenantId_CandidateId_OccurredAtUtc",
                schema: "hrms",
                table: "CandidateActivities",
                columns: new[] { "TenantId", "CandidateId", "OccurredAtUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CandidateDocuments_CandidateId",
                schema: "hrms",
                table: "CandidateDocuments",
                column: "CandidateId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CandidateDocuments_TenantId",
                schema: "hrms",
                table: "CandidateDocuments",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CandidateDocuments_TenantId_CandidateId_DocumentType",
                schema: "hrms",
                table: "CandidateDocuments",
                columns: new[] { "TenantId", "CandidateId", "DocumentType" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CandidateInterviews_CandidateId",
                schema: "hrms",
                table: "CandidateInterviews",
                column: "CandidateId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CandidateInterviews_TenantId",
                schema: "hrms",
                table: "CandidateInterviews",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CandidateInterviews_TenantId_CandidateId_RoundNumber",
                schema: "hrms",
                table: "CandidateInterviews",
                columns: new[] { "TenantId", "CandidateId", "RoundNumber" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CandidateInterviews_TenantId_Status",
                schema: "hrms",
                table: "CandidateInterviews",
                columns: new[] { "TenantId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Candidates_TenantId",
                schema: "hrms",
                table: "Candidates",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Candidates_TenantId_CandidateCode",
                schema: "hrms",
                table: "Candidates",
                columns: new[] { "TenantId", "CandidateCode" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Candidates_TenantId_ConvertedStaffMemberId",
                schema: "hrms",
                table: "Candidates",
                columns: new[] { "TenantId", "ConvertedStaffMemberId" },
                unique: true,
                filter: "[TenantId] IS NOT NULL AND [ConvertedStaffMemberId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Candidates_TenantId_IntendedBranchId",
                schema: "hrms",
                table: "Candidates",
                columns: new[] { "TenantId", "IntendedBranchId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Candidates_TenantId_IntendedDepartmentId",
                schema: "hrms",
                table: "Candidates",
                columns: new[] { "TenantId", "IntendedDepartmentId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Candidates_TenantId_Status",
                schema: "hrms",
                table: "Candidates",
                columns: new[] { "TenantId", "Status" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CandidateActivities", schema: "hrms");

            migrationBuilder.DropTable(name: "CandidateDocuments", schema: "hrms");

            migrationBuilder.DropTable(name: "CandidateInterviews", schema: "hrms");

            migrationBuilder.DropTable(name: "Candidates", schema: "hrms");

            migrationBuilder.DropIndex(
                name: "IX_LeaveBalanceMovements_TenantId_IdempotencyKey",
                schema: "hrms",
                table: "LeaveBalanceMovements"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LeaveBalanceMovements_TenantId_IdempotencyKey",
                schema: "hrms",
                table: "LeaveBalanceMovements",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true
            );
        }
    }
}
