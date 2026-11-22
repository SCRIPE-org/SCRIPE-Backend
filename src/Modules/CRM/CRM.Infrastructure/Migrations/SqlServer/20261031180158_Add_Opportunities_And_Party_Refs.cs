using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Add_Opportunities_And_Party_Refs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "SourceCode",
                schema: "crm",
                table: "crm_leads",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64
            );

            migrationBuilder.AddColumn<Guid>(
                name: "AccountId",
                schema: "crm",
                table: "crm_leads",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "OrganizationPartyId",
                schema: "crm",
                table: "crm_leads",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "PersonPartyId",
                schema: "crm",
                table: "crm_leads",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "QualificationDecision",
                schema: "crm",
                table: "crm_leads",
                type: "int",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "crm_account_party_refs",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartyTypeSnapshot = table.Column<int>(type: "int", nullable: false),
                    CommercialTierCode = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    PreferredCurrencyCode = table.Column<string>(
                        type: "nvarchar(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerTeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CommercialNotes = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_crm_account_party_refs", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_contact_party_refs",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonPartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrimaryAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    JobTitleSnapshot = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    DepartmentName = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerTeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CommercialNotes = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_crm_contact_party_refs", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_opportunities",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(
                        type: "nvarchar(240)",
                        maxLength: 240,
                        nullable: false
                    ),
                    LeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PipelineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StageKey = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    StageLabelEnSnapshot = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    StageLabelArSnapshot = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    PipelineVersionSnapshot = table.Column<int>(type: "int", nullable: false),
                    LastActiveStageKey = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerTeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DealKind = table.Column<int>(type: "int", nullable: false),
                    HqOutcomeKind = table.Column<int>(type: "int", nullable: true),
                    TargetExistingTenantId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    EstimatedAmount = table.Column<decimal>(
                        type: "decimal(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CurrencyCode = table.Column<string>(
                        type: "nvarchar(3)",
                        maxLength: 3,
                        nullable: false,
                        defaultValue: "SAR"
                    ),
                    TargetCloseDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    LossReasonCode = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    CompetitorName = table.Column<string>(
                        type: "nvarchar(160)",
                        maxLength: 160,
                        nullable: true
                    ),
                    CloseNotes = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    ApprovalEvidenceRef = table.Column<string>(
                        type: "nvarchar(512)",
                        maxLength: 512,
                        nullable: true
                    ),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DirectCreateSource = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    DirectCreateRationale = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ExitChecklistJson = table.Column<string>(
                        type: "nvarchar(4000)",
                        maxLength: 4000,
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
                    table.PrimaryKey("PK_crm_opportunities", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_opportunity_stage_history",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PipelineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PipelineVersion = table.Column<int>(type: "int", nullable: false),
                    FromStageKey = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    ToStageKey = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    FromStageLabelEnSnapshot = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    FromStageLabelArSnapshot = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    ToStageLabelEnSnapshot = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    ToStageLabelArSnapshot = table.Column<string>(
                        type: "nvarchar(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    FromStatus = table.Column<int>(type: "int", nullable: false),
                    ToStatus = table.Column<int>(type: "int", nullable: false),
                    TransitionKind = table.Column<int>(type: "int", nullable: false),
                    UsedStageOverride = table.Column<bool>(type: "bit", nullable: false),
                    Reason = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_opportunity_stage_history", x => x.Id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_ConvertedAccountId",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "ConvertedAccountId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_OrganizationPartyId",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "OrganizationPartyId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_PersonPartyId",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "PersonPartyId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_TenantId",
                schema: "crm",
                table: "crm_account_party_refs",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_TenantId_OwnerTeamId",
                schema: "crm",
                table: "crm_account_party_refs",
                columns: new[] { "TenantId", "OwnerTeamId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_TenantId_OwnerUserId",
                schema: "crm",
                table: "crm_account_party_refs",
                columns: new[] { "TenantId", "OwnerUserId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_TenantId_PartyId",
                schema: "crm",
                table: "crm_account_party_refs",
                columns: new[] { "TenantId", "PartyId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_TenantId",
                schema: "crm",
                table: "crm_contact_party_refs",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_TenantId_OwnerTeamId",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "TenantId", "OwnerTeamId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_TenantId_OwnerUserId",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "TenantId", "OwnerUserId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_TenantId_PersonPartyId",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "TenantId", "PersonPartyId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_TenantId_PrimaryAccountId",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "TenantId", "PrimaryAccountId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId",
                schema: "crm",
                table: "crm_opportunities",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_AccountId",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "AccountId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_CurrencyCode_Status",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "CurrencyCode", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_LeadId",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "LeadId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_OwnerTeamId",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "OwnerTeamId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_OwnerUserId",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "OwnerUserId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_PartyId",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "PartyId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_Status_StageKey",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "Status", "StageKey" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TenantId",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TenantId_OccurredAtUtc",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                columns: new[] { "TenantId", "OccurredAtUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TenantId_OpportunityId",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                columns: new[] { "TenantId", "OpportunityId" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_account_party_refs", schema: "crm");

            migrationBuilder.DropTable(name: "crm_contact_party_refs", schema: "crm");

            migrationBuilder.DropTable(name: "crm_opportunities", schema: "crm");

            migrationBuilder.DropTable(name: "crm_opportunity_stage_history", schema: "crm");

            migrationBuilder.DropIndex(
                name: "IX_crm_leads_TenantId_ConvertedAccountId",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropIndex(
                name: "IX_crm_leads_TenantId_OrganizationPartyId",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropIndex(
                name: "IX_crm_leads_TenantId_PersonPartyId",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "AccountId", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(
                name: "OrganizationPartyId",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "PersonPartyId", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(
                name: "QualificationDecision",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.AlterColumn<string>(
                name: "SourceCode",
                schema: "crm",
                table: "crm_leads",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64,
                oldNullable: true
            );
        }
    }
}
