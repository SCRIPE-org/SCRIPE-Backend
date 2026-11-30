using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Sprint5_TrainingSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrainingSessions",
                schema: "academy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GroupNameEn = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    GroupNameAr = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    OfferingNameEn = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    OfferingNameAr = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    StartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TimeZoneId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    OccurrenceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ObjectivesEn = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ObjectivesAr = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    LocationMode = table.Column<int>(type: "int", nullable: false),
                    ExternalLocationId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    LocationNameEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    LocationNameAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    PartnerReservationReference = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    VenueReservationId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CancellationReason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    RowVersion = table.Column<byte[]>(
                        type: "varbinary(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainingSessions", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "TrainingSessionSchedulingFences",
                schema: "academy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainingSessionSchedulingFences", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "TrainingSessionCoaches",
                schema: "academy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    IsSubstitute = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainingSessionCoaches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrainingSessionCoaches_TrainingSessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "academy",
                        principalTable: "TrainingSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_SessionId",
                schema: "academy",
                table: "TrainingSessionCoaches",
                column: "SessionId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_TenantId_SessionId",
                schema: "academy",
                table: "TrainingSessionCoaches",
                columns: new[] { "TenantId", "SessionId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessionCoaches_TenantId_StaffMemberId_SessionId",
                schema: "academy",
                table: "TrainingSessionCoaches",
                columns: new[] { "TenantId", "StaffMemberId", "SessionId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_TenantId_BranchId_StartUtc",
                schema: "academy",
                table: "TrainingSessions",
                columns: new[] { "TenantId", "BranchId", "StartUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_TenantId_GroupId_StartUtc",
                schema: "academy",
                table: "TrainingSessions",
                columns: new[] { "TenantId", "GroupId", "StartUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingSessions_TenantId_StartUtc",
                schema: "academy",
                table: "TrainingSessions",
                columns: new[] { "TenantId", "StartUtc" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "TrainingSessionCoaches", schema: "academy");

            migrationBuilder.DropTable(name: "TrainingSessionSchedulingFences", schema: "academy");

            migrationBuilder.DropTable(name: "TrainingSessions", schema: "academy");
        }
    }
}
