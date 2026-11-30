using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Academy.Infrastructure.Migrations.SqlServer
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
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NameEn = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    NameAr = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    MinCapacity = table.Column<int>(type: "int", nullable: false),
                    MaxCapacity = table.Column<int>(type: "int", nullable: false),
                    ActiveMemberCount = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ScheduleDescriptionEn = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    ScheduleDescriptionAr = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: true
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
                    table.PrimaryKey("PK_TrainingGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrainingGroups_Offerings_OfferingId",
                        column: x => x.OfferingId,
                        principalSchema: "academy",
                        principalTable: "Offerings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "GroupCoaches",
                schema: "academy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<int>(type: "int", nullable: false),
                    AssignedDate = table.Column<DateOnly>(type: "date", nullable: false),
                    UnassignedDate = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("PK_GroupCoaches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GroupCoaches_TrainingGroups_GroupId",
                        column: x => x.GroupId,
                        principalSchema: "academy",
                        principalTable: "TrainingGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "GroupMemberships",
                schema: "academy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnrollmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AthleteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TransferReason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: true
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
                    table.PrimaryKey("PK_GroupMemberships", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GroupMemberships_Athletes_AthleteId",
                        column: x => x.AthleteId,
                        principalSchema: "academy",
                        principalTable: "Athletes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_GroupMemberships_Enrollments_EnrollmentId",
                        column: x => x.EnrollmentId,
                        principalSchema: "academy",
                        principalTable: "Enrollments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_GroupMemberships_TrainingGroups_GroupId",
                        column: x => x.GroupId,
                        principalSchema: "academy",
                        principalTable: "TrainingGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_GroupId",
                schema: "academy",
                table: "GroupCoaches",
                column: "GroupId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_TenantId_GroupId",
                schema: "academy",
                table: "GroupCoaches",
                columns: new[] { "TenantId", "GroupId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupCoaches_TenantId_StaffMemberId",
                schema: "academy",
                table: "GroupCoaches",
                columns: new[] { "TenantId", "StaffMemberId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_AthleteId",
                schema: "academy",
                table: "GroupMemberships",
                column: "AthleteId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_EnrollmentId",
                schema: "academy",
                table: "GroupMemberships",
                column: "EnrollmentId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_GroupId",
                schema: "academy",
                table: "GroupMemberships",
                column: "GroupId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TenantId_AthleteId",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "TenantId", "AthleteId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TenantId_EnrollmentId",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "TenantId", "EnrollmentId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TenantId_GroupId",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "TenantId", "GroupId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GroupMemberships_TenantId_Status",
                schema: "academy",
                table: "GroupMemberships",
                columns: new[] { "TenantId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_OfferingId",
                schema: "academy",
                table: "TrainingGroups",
                column: "OfferingId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_TenantId_OfferingId",
                schema: "academy",
                table: "TrainingGroups",
                columns: new[] { "TenantId", "OfferingId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TrainingGroups_TenantId_Status",
                schema: "academy",
                table: "TrainingGroups",
                columns: new[] { "TenantId", "Status" }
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
