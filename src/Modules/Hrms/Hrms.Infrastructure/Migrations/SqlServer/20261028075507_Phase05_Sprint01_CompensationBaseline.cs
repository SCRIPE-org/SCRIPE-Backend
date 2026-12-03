using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Phase05_Sprint01_CompensationBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CompensationRecords",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WageBasis = table.Column<int>(type: "int", nullable: false),
                    BaseRate = table.Column<decimal>(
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
                    SourceContractId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangeReason = table.Column<string>(
                        type: "nvarchar(250)",
                        maxLength: 250,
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
                    table.PrimaryKey("PK_CompensationRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompensationRecords_EmploymentContracts_SourceContractId",
                        column: x => x.SourceContractId,
                        principalSchema: "hrms",
                        principalTable: "EmploymentContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull
                    );
                    table.ForeignKey(
                        name: "FK_CompensationRecords_StaffMembers_StaffMemberId",
                        column: x => x.StaffMemberId,
                        principalSchema: "hrms",
                        principalTable: "StaffMembers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CompensationRecords_SourceContractId",
                schema: "hrms",
                table: "CompensationRecords",
                column: "SourceContractId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CompensationRecords_StaffMemberId",
                schema: "hrms",
                table: "CompensationRecords",
                column: "StaffMemberId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CompensationRecords_TenantId",
                schema: "hrms",
                table: "CompensationRecords",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CompensationRecords_TenantId_StaffMemberId_EffectiveFrom",
                schema: "hrms",
                table: "CompensationRecords",
                columns: new[] { "TenantId", "StaffMemberId", "EffectiveFrom" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CompensationRecords_TenantId_StaffMemberId_IsActive",
                schema: "hrms",
                table: "CompensationRecords",
                columns: new[] { "TenantId", "StaffMemberId", "IsActive" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CompensationRecords", schema: "hrms");
        }
    }
}
