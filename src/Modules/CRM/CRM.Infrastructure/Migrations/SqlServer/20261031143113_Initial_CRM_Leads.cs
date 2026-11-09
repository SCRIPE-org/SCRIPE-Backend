using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Initial_CRM_Leads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "crm");

            migrationBuilder.CreateTable(
                name: "crm_idempotency_receipts",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationKey = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    IdempotencyKeyHash = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    PayloadHash = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    PayloadVersion = table.Column<int>(type: "int", nullable: false),
                    TargetEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StatusCode = table.Column<int>(type: "int", nullable: false),
                    ResponsePayloadJson = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: false
                    ),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReplayCount = table.Column<int>(type: "int", nullable: false),
                    LastReplayedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_crm_idempotency_receipts", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_leads",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerTeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Title = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    FirstName = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    LastName = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ContactName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CompanyName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    SubmissionCompanyName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    SubmissionContactName = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    Email = table.Column<string>(
                        type: "nvarchar(254)",
                        maxLength: 254,
                        nullable: true
                    ),
                    SubmissionEmail = table.Column<string>(
                        type: "nvarchar(254)",
                        maxLength: 254,
                        nullable: true
                    ),
                    Phone = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    SubmissionPhone = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    Notes = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    SubmissionMessage = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SourceCode = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    SourceReference = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
                        nullable: true
                    ),
                    EstimatedValue = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: true
                    ),
                    Currency = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false,
                        defaultValue: "SAR"
                    ),
                    DisqualificationReason = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    DisqualificationReasonCode = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    QualificationNotes = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    QualifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    QualifiedByUserId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    DisqualifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConvertedAccountId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ConvertedContactId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ConvertedOpportunityId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    ConvertedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VerifiedPartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(
                        type: "varbinary(16)",
                        maxLength: 16,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_crm_leads", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_legacy_origins",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyTable = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    LegacyId = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    CrmEntityType = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    CrmEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MigratedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_crm_legacy_origins", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_party_operation_correlations",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CrmEntityType = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    CrmEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationKind = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    CorrelatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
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
                    table.PrimaryKey("PK_crm_party_operation_correlations", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipelines",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    NameEn = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    NameAr = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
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
                    table.PrimaryKey("PK_crm_pipelines", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_record_manager_grants",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ManagerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScopeKind = table.Column<int>(type: "int", nullable: false),
                    TargetTeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TargetOwnerUserId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    TargetEntityType = table.Column<int>(type: "int", nullable: true),
                    TargetEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GrantedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_crm_record_manager_grants", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "InboxMessages",
                schema: "crm",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HandlerName = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    ProcessedOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxMessages", x => new { x.EventId, x.HandlerName });
                }
            );

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OccurredOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ProcessedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(max)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipeline_stages",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PipelineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StageKey = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    LabelEn = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    LabelAr = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    ProbabilityPercent = table.Column<int>(type: "int", nullable: true),
                    RequiredExitFieldsJson = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_crm_pipeline_stages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_stages_crm_pipelines_PipelineId",
                        column: x => x.PipelineId,
                        principalSchema: "crm",
                        principalTable: "crm_pipelines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_TenantId",
                schema: "crm",
                table: "crm_idempotency_receipts",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_TenantId_OperationKey_IdempotencyKeyHash",
                schema: "crm",
                table: "crm_idempotency_receipts",
                columns: new[] { "TenantId", "OperationKey", "IdempotencyKeyHash" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId",
                schema: "crm",
                table: "crm_leads",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_CreatedAt",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_Email",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "Email" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_OwnerTeamId",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "OwnerTeamId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_OwnerUserId",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "OwnerUserId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_Status",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_TenantId",
                schema: "crm",
                table: "crm_legacy_origins",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_TenantId_LegacyTable_LegacyId",
                schema: "crm",
                table: "crm_legacy_origins",
                columns: new[] { "TenantId", "LegacyTable", "LegacyId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_party_operation_correlations_TenantId",
                schema: "crm",
                table: "crm_party_operation_correlations",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_party_operation_correlations_TenantId_CrmEntityType_CrmEntityId",
                schema: "crm",
                table: "crm_party_operation_correlations",
                columns: new[] { "TenantId", "CrmEntityType", "CrmEntityId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_party_operation_correlations_TenantId_PartyId",
                schema: "crm",
                table: "crm_party_operation_correlations",
                columns: new[] { "TenantId", "PartyId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_PipelineId_SortOrder",
                schema: "crm",
                table: "crm_pipeline_stages",
                columns: new[] { "PipelineId", "SortOrder" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_PipelineId_StageKey",
                schema: "crm",
                table: "crm_pipeline_stages",
                columns: new[] { "PipelineId", "StageKey" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_TenantId",
                schema: "crm",
                table: "crm_pipeline_stages",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_TenantId",
                schema: "crm",
                table: "crm_pipelines",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_TenantId_Key",
                schema: "crm",
                table: "crm_pipelines",
                columns: new[] { "TenantId", "Key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_TenantId",
                schema: "crm",
                table: "crm_record_manager_grants",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_TenantId_ManagerUserId_RevokedAtUtc_ExpiresAtUtc",
                schema: "crm",
                table: "crm_record_manager_grants",
                columns: new[] { "TenantId", "ManagerUserId", "RevokedAtUtc", "ExpiresAtUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_InboxMessages_ProcessedOn",
                schema: "crm",
                table: "InboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_OutboxMessages_ProcessedOn",
                schema: "crm",
                table: "OutboxMessages",
                column: "ProcessedOn"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_idempotency_receipts", schema: "crm");

            migrationBuilder.DropTable(name: "crm_leads", schema: "crm");

            migrationBuilder.DropTable(name: "crm_legacy_origins", schema: "crm");

            migrationBuilder.DropTable(name: "crm_party_operation_correlations", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipeline_stages", schema: "crm");

            migrationBuilder.DropTable(name: "crm_record_manager_grants", schema: "crm");

            migrationBuilder.DropTable(name: "InboxMessages", schema: "crm");

            migrationBuilder.DropTable(name: "OutboxMessages", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipelines", schema: "crm");
        }
    }
}
