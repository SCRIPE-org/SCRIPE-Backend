using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Phase05_Sprint02_CompensationComponents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CompensationComponents",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<int>(type: "int", nullable: false),
                    Frequency = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: false
                    ),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Amount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsTaxable = table.Column<bool>(type: "bit", nullable: false),
                    IsSubjectToSocialInsurance = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CancellationReason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CancelledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelledByUserId = table.Column<Guid>(
                        type: "uniqueidentifier",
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
                    table.PrimaryKey("PK_CompensationComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompensationComponents_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CompensationComponents_StaffMemberId",
                schema: "hrms",
                table: "CompensationComponents",
                column: "StaffMemberId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CompensationComponents_TenantId",
                schema: "hrms",
                table: "CompensationComponents",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CompensationComponents_TenantId_StaffMemberId_Category",
                schema: "hrms",
                table: "CompensationComponents",
                columns: new[] { "TenantId", "StaffMemberId", "Category" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CompensationComponents_TenantId_StaffMemberId_EffectiveFrom",
                schema: "hrms",
                table: "CompensationComponents",
                columns: new[] { "TenantId", "StaffMemberId", "EffectiveFrom" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CompensationComponents_TenantId_StaffMemberId_Status",
                schema: "hrms",
                table: "CompensationComponents",
                columns: new[] { "TenantId", "StaffMemberId", "Status" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CompensationComponents", schema: "hrms");
        }
    }
}
