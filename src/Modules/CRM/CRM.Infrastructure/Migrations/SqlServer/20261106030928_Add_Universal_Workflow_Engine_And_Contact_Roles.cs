using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Add_Universal_Workflow_Engine_And_Contact_Roles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EntityType",
                schema: "crm",
                table: "crm_pipelines",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "deal"
            );

            migrationBuilder.AddColumn<bool>(
                name: "IsDefault",
                schema: "crm",
                table: "crm_pipelines",
                type: "bit",
                nullable: false,
                defaultValue: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PropertiesJson",
                schema: "crm",
                table: "crm_pipelines",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "transitions_json",
                schema: "crm",
                table: "crm_pipelines",
                type: "nvarchar(max)",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "CanvasX",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "int",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "CanvasY",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "int",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "MigratedToStageId",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "PropertiesJson",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "SlaTargetDays",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "int",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "StatusCategory",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "in_progress"
            );

            migrationBuilder.AddColumn<bool>(
                name: "TriggerDealConversion",
                schema: "crm",
                table: "crm_pipeline_stages",
                type: "bit",
                nullable: false,
                defaultValue: false
            );

            migrationBuilder.AddColumn<DateTime>(
                name: "EnteredStageAtUtc",
                schema: "crm",
                table: "crm_leads",
                type: "datetime2",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "PipelineId",
                schema: "crm",
                table: "crm_leads",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "StageId",
                schema: "crm",
                table: "crm_leads",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "StageKey",
                schema: "crm",
                table: "crm_leads",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "StageLabelArSnapshot",
                schema: "crm",
                table: "crm_leads",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "StageLabelEnSnapshot",
                schema: "crm",
                table: "crm_leads",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "crm_deal_contact_roles",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContactPartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StakeholderRole = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false,
                        defaultValue: "DecisionMaker"
                    ),
                    IsPrimary = table.Column<bool>(
                        type: "bit",
                        nullable: false,
                        defaultValue: false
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
                    table.PrimaryKey("PK_crm_deal_contact_roles", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipeline_transitions",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PipelineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    FromStageKeysJson = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    ToStageKey = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    Direction = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false,
                        defaultValue: "forward"
                    ),
                    SourcePort = table.Column<string>(
                        type: "nvarchar(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    TargetPort = table.Column<string>(
                        type: "nvarchar(16)",
                        maxLength: 16,
                        nullable: true
                    ),
                    DomainEventKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false,
                        defaultValue: "GenericEvent"
                    ),
                    TriggersJson = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    PropertiesJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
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
                    table.PrimaryKey("PK_crm_pipeline_transitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_transitions_crm_pipelines_PipelineId",
                        column: x => x.PipelineId,
                        principalSchema: "crm",
                        principalTable: "crm_pipelines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_tenant_settings",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BaseCurrencyCode = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    DefaultDealCurrencyCode = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    AutoConvertAmountsToBase = table.Column<bool>(type: "bit", nullable: false),
                    ShowDualCurrencyBadges = table.Column<bool>(type: "bit", nullable: false),
                    AllowUserCurrencyOverride = table.Column<bool>(type: "bit", nullable: false),
                    SnapshotExchangeRateOnDealCreation = table.Column<bool>(
                        type: "bit",
                        nullable: false
                    ),
                    StageGateStrictness = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    RequireVerifiedPartyOnProposal = table.Column<bool>(
                        type: "bit",
                        nullable: false
                    ),
                    RequireCloseNotesOnWin = table.Column<bool>(type: "bit", nullable: false),
                    DefaultLeadSource = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    SlaLeadResponseHours = table.Column<int>(type: "int", nullable: false),
                    StalledDealThresholdDays = table.Column<int>(type: "int", nullable: false),
                    DuplicateDetectionMode = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    LeadAutoAssignmentRule = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    EnableCatalogPricingQuoteHandoff = table.Column<bool>(
                        type: "bit",
                        nullable: false
                    ),
                    EnableVenueAcademyCommercialHandoff = table.Column<bool>(
                        type: "bit",
                        nullable: false
                    ),
                    AutoCreateWorkItemsOnStageMove = table.Column<bool>(
                        type: "bit",
                        nullable: false
                    ),
                    DefaultCommunicationChannel = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    AutoSyncPartyKernelOnConvert = table.Column<bool>(type: "bit", nullable: false),
                    CustomFieldsConfigJson = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: true
                    ),
                    DefaultDealViewMode = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    DefaultPipelineCode = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    CardDensity = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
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
                    table.PrimaryKey("PK_crm_tenant_settings", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_user_preferences",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OverrideCurrencyCode = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: true
                    ),
                    DefaultDealViewMode = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    DefaultPipelineCode = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    CardDensity = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    AutoConvertAmountsOverride = table.Column<bool>(type: "bit", nullable: true),
                    ShowDualCurrencyBadgesOverride = table.Column<bool>(
                        type: "bit",
                        nullable: true
                    ),
                    DailyDigestEnabled = table.Column<bool>(type: "bit", nullable: false),
                    StageMoveNotificationsEnabled = table.Column<bool>(
                        type: "bit",
                        nullable: false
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
                    table.PrimaryKey("PK_crm_user_preferences", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "IdempotencyReceipts",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorKey = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    Operation = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    KeyHash = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    PayloadHash = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    Status = table.Column<short>(type: "smallint", nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsEncrypted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeaseExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdempotencyReceipts", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipeline_rules",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(
                        type: "nvarchar(32)",
                        maxLength: 32,
                        nullable: false
                    ),
                    RuleTypeKey = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    TitleEn = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    TitleAr = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ConfigurationJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_crm_pipeline_rules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_crm_pipeline_rules_crm_pipeline_transitions_TransitionId",
                        column: x => x.TransitionId,
                        principalSchema: "crm",
                        principalTable: "crm_pipeline_transitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_PipelineId_StageKey",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "PipelineId", "StageKey" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TenantId",
                schema: "crm",
                table: "crm_deal_contact_roles",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TenantId_OpportunityId_ContactPartyId",
                schema: "crm",
                table: "crm_deal_contact_roles",
                columns: new[] { "TenantId", "OpportunityId", "ContactPartyId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TenantId_OpportunityId_StakeholderRole",
                schema: "crm",
                table: "crm_deal_contact_roles",
                columns: new[] { "TenantId", "OpportunityId", "StakeholderRole" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_TenantId",
                schema: "crm",
                table: "crm_pipeline_rules",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_TransitionId_Category_SortOrder",
                schema: "crm",
                table: "crm_pipeline_rules",
                columns: new[] { "TransitionId", "Category", "SortOrder" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_PipelineId_ToStageKey",
                schema: "crm",
                table: "crm_pipeline_transitions",
                columns: new[] { "PipelineId", "ToStageKey" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_TenantId",
                schema: "crm",
                table: "crm_pipeline_transitions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_tenant_settings_TenantId",
                schema: "crm",
                table: "crm_tenant_settings",
                column: "TenantId",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_TenantId",
                schema: "crm",
                table: "crm_user_preferences",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_TenantId_UserId",
                schema: "crm",
                table: "crm_user_preferences",
                columns: new[] { "TenantId", "UserId" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "crm",
                table: "IdempotencyReceipts",
                column: "ExpiresAtUtc"
            );

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "crm",
                table: "IdempotencyReceipts",
                columns: new[] { "TenantId", "ActorKey", "Operation", "KeyHash" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_deal_contact_roles", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipeline_rules", schema: "crm");

            migrationBuilder.DropTable(name: "crm_tenant_settings", schema: "crm");

            migrationBuilder.DropTable(name: "crm_user_preferences", schema: "crm");

            migrationBuilder.DropTable(name: "IdempotencyReceipts", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipeline_transitions", schema: "crm");

            migrationBuilder.DropIndex(
                name: "IX_crm_leads_TenantId_PipelineId_StageKey",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "EntityType", schema: "crm", table: "crm_pipelines");

            migrationBuilder.DropColumn(name: "IsDefault", schema: "crm", table: "crm_pipelines");

            migrationBuilder.DropColumn(
                name: "PropertiesJson",
                schema: "crm",
                table: "crm_pipelines"
            );

            migrationBuilder.DropColumn(
                name: "transitions_json",
                schema: "crm",
                table: "crm_pipelines"
            );

            migrationBuilder.DropColumn(
                name: "CanvasX",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "CanvasY",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "MigratedToStageId",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "PropertiesJson",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "SlaTargetDays",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "StatusCategory",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "TriggerDealConversion",
                schema: "crm",
                table: "crm_pipeline_stages"
            );

            migrationBuilder.DropColumn(
                name: "EnteredStageAtUtc",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "PipelineId", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(name: "StageId", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(name: "StageKey", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(
                name: "StageLabelArSnapshot",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(
                name: "StageLabelEnSnapshot",
                schema: "crm",
                table: "crm_leads"
            );
        }
    }
}
