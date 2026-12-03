using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hrms.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Phase01_EmployeeCore_And_JobCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AdditionalDepartmentIds",
                schema: "hrms",
                table: "StaffMembers",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DirectManagerId",
                schema: "hrms",
                table: "StaffMembers",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "EmployeeCode",
                schema: "hrms",
                table: "StaffMembers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: ""
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "HireDate",
                schema: "hrms",
                table: "StaffMembers",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified)
            );

            migrationBuilder.AddColumn<Guid>(
                name: "HomeBranchId",
                schema: "hrms",
                table: "StaffMembers",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "JobDefinitionId",
                schema: "hrms",
                table: "StaffMembers",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "JobGradeId",
                schema: "hrms",
                table: "StaffMembers",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                schema: "hrms",
                table: "StaffMembers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "PrimaryDepartmentId",
                schema: "hrms",
                table: "StaffMembers",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "JobDefinitions",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Title = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_JobDefinitions", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "JobGrades",
                schema: "hrms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Label = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_JobGrades", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffMembers_DirectManagerId",
                schema: "hrms",
                table: "StaffMembers",
                column: "DirectManagerId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffMembers_HomeBranchId",
                schema: "hrms",
                table: "StaffMembers",
                column: "HomeBranchId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffMembers_PrimaryDepartmentId",
                schema: "hrms",
                table: "StaffMembers",
                column: "PrimaryDepartmentId"
            );

            migrationBuilder.Sql(
                @"
                UPDATE [hrms].[StaffMembers]
                SET [EmployeeCode] = 'EMP-' + UPPER(SUBSTRING(REPLACE(CONVERT(VARCHAR(36), [Id]), '-', ''), 1, 8))
                WHERE [EmployeeCode] = '' OR [EmployeeCode] IS NULL;
                UPDATE [hrms].[StaffMembers]
                SET [HireDate] = [CreatedAt]
                WHERE [HireDate] = '0001-01-01 00:00:00' OR [HireDate] IS NULL;
            "
            );

            migrationBuilder.CreateIndex(
                name: "IX_StaffMembers_TenantId_EmployeeCode",
                schema: "hrms",
                table: "StaffMembers",
                columns: new[] { "TenantId", "EmployeeCode" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_JobDefinitions_TenantId",
                schema: "hrms",
                table: "JobDefinitions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_JobDefinitions_TenantId_Code",
                schema: "hrms",
                table: "JobDefinitions",
                columns: new[] { "TenantId", "Code" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_JobGrades_TenantId",
                schema: "hrms",
                table: "JobGrades",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_JobGrades_TenantId_Code",
                schema: "hrms",
                table: "JobGrades",
                columns: new[] { "TenantId", "Code" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "JobDefinitions", schema: "hrms");

            migrationBuilder.DropTable(name: "JobGrades", schema: "hrms");

            migrationBuilder.DropIndex(
                name: "IX_StaffMembers_DirectManagerId",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropIndex(
                name: "IX_StaffMembers_HomeBranchId",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropIndex(
                name: "IX_StaffMembers_PrimaryDepartmentId",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropIndex(
                name: "IX_StaffMembers_TenantId_EmployeeCode",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropColumn(
                name: "AdditionalDepartmentIds",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropColumn(
                name: "DirectManagerId",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropColumn(
                name: "EmployeeCode",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropColumn(name: "HireDate", schema: "hrms", table: "StaffMembers");

            migrationBuilder.DropColumn(
                name: "HomeBranchId",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropColumn(
                name: "JobDefinitionId",
                schema: "hrms",
                table: "StaffMembers"
            );

            migrationBuilder.DropColumn(name: "JobGradeId", schema: "hrms", table: "StaffMembers");

            migrationBuilder.DropColumn(name: "Phone", schema: "hrms", table: "StaffMembers");

            migrationBuilder.DropColumn(
                name: "PrimaryDepartmentId",
                schema: "hrms",
                table: "StaffMembers"
            );
        }
    }
}
