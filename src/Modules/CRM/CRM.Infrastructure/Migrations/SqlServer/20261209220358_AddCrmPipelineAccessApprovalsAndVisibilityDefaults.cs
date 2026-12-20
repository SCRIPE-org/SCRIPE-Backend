using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddCrmPipelineAccessApprovalsAndVisibilityDefaults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccountVisibilityDefault",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "team"
            );

            migrationBuilder.AddColumn<string>(
                name: "ActivityVisibilityDefault",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "team"
            );

            migrationBuilder.AddColumn<string>(
                name: "ContactVisibilityDefault",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "team"
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DefaultInboundTeamId",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "LeadVisibilityDefault",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "own"
            );

            migrationBuilder.AddColumn<string>(
                name: "OpportunityVisibilityDefault",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "own"
            );

            migrationBuilder.AddColumn<int>(
                name: "AccessMode",
                schema: "crm",
                table: "crm_pipelines",
                type: "int",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.CreateTable(
                name: "crm_approval_decisions",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PipelineId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TransitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FromStageKey = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    ToStageKey = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    RoleKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ApproverUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    AmountSnapshot = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CurrencyCode = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    DecisionNotes = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    PayloadHash = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: true
                    ),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_crm_approval_decisions", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipeline_access",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PipelineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrincipalKind = table.Column<string>(
                        type: "nvarchar(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    PrincipalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccessLevel = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    GrantedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_crm_pipeline_access", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_TenantId_OpportunityId",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[] { "TenantId", "OpportunityId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_TenantId_OpportunityId_ToStageKey_Status",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[] { "TenantId", "OpportunityId", "ToStageKey", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_TenantId_PipelineId",
                schema: "crm",
                table: "crm_pipeline_access",
                columns: new[] { "TenantId", "PipelineId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_TenantId_PrincipalKind_PrincipalId_PipelineId",
                schema: "crm",
                table: "crm_pipeline_access",
                columns: new[] { "TenantId", "PrincipalKind", "PrincipalId", "PipelineId" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_approval_decisions", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipeline_access", schema: "crm");

            migrationBuilder.DropColumn(
                name: "AccountVisibilityDefault",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "ActivityVisibilityDefault",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "ContactVisibilityDefault",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "DefaultInboundTeamId",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "LeadVisibilityDefault",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "OpportunityVisibilityDefault",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(name: "AccessMode", schema: "crm", table: "crm_pipelines");
        }
    }
}
