using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Phase02_Sprint02_Employment_Contracts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmploymentContracts",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffMemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContractNumber = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    ContractType = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SignedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    JobTitle = table.Column<string>(
                        type: "nvarchar(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    JobGradeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LegalEmployerName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    WorkingHoursPerWeek = table.Column<decimal>(
                        type: "decimal(5,2)",
                        precision: 5,
                        scale: 2,
                        nullable: true
                    ),
                    NoticePeriodDays = table.Column<int>(type: "int", nullable: true),
                    BaseSalary = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: true
                    ),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    DocumentMediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DocumentFileName = table.Column<string>(
                        type: "nvarchar(260)",
                        maxLength: 260,
                        nullable: true
                    ),
                    Notes = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    PreviousContractId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    AmendmentReason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmploymentContracts", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_EmploymentContracts_StaffMemberId",
                schema: "hrms",
                table: "EmploymentContracts",
                column: "StaffMemberId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EmploymentContracts_TenantId",
                schema: "hrms",
                table: "EmploymentContracts",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EmploymentContracts_TenantId_ContractNumber",
                schema: "hrms",
                table: "EmploymentContracts",
                columns: new[] { "TenantId", "ContractNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_EmploymentContracts_TenantId_EndDate",
                schema: "hrms",
                table: "EmploymentContracts",
                columns: new[] { "TenantId", "EndDate" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_EmploymentContracts_TenantId_StaffMemberId_IsActive",
                schema: "hrms",
                table: "EmploymentContracts",
                columns: new[] { "TenantId", "StaffMemberId", "IsActive" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "EmploymentContracts", schema: "hrms");
        }
    }
}
