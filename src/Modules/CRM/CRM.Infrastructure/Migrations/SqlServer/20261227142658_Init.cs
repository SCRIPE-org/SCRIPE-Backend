using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "crm");

            migrationBuilder.CreateTable(
                name: "crm_account_contact_refs",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CanonicalContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContactTypeSnapshot = table.Column<int>(type: "int", nullable: false),
                    CommercialTierCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    PreferredCurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerTeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CommercialNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_account_contact_refs", x => x.Id);
                });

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
                    FromStageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ToStageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RoleKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ApproverUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    AmountSnapshot = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    DecisionNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PayloadHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_approval_decisions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_contact_operation_correlations",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CrmEntityType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CrmEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CanonicalContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CorrelatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_contact_operation_correlations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_deal_contact_roles",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CanonicalContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StakeholderRole = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, defaultValue: "DecisionMaker"),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_deal_contact_roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_idempotency_receipts",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IdempotencyKeyHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PayloadHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PayloadVersion = table.Column<int>(type: "int", nullable: false),
                    TargetEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StatusCode = table.Column<int>(type: "int", nullable: false),
                    ResponsePayloadJson = table.Column<string>(type: "nvarchar(max)", maxLength: 64000, nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReplayCount = table.Column<int>(type: "int", nullable: false),
                    LastReplayedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_idempotency_receipts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_leads",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerTeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    LastName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ContactName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CompanyName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SubmissionCompanyName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SubmissionContactName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    SubmissionEmail = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SubmissionPhone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    SubmissionMessage = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SourceCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    SourceReference = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    EstimatedValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "SAR"),
                    DisqualificationReason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DisqualificationReasonCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    QualificationNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    QualifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    QualifiedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DisqualifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    QualificationDecision = table.Column<int>(type: "int", nullable: true),
                    OrganizationContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PersonContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConvertedAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConvertedContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConvertedOpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConvertedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VerifiedContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PipelineId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    StageLabelEnSnapshot = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    StageLabelArSnapshot = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    EnteredStageAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_leads", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_legacy_origins",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyTable = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LegacyId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    CrmEntityType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CrmEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MigratedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_legacy_origins", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_opportunities",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(240)", maxLength: 240, nullable: false),
                    LeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CanonicalContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PipelineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StageLabelEnSnapshot = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    StageLabelArSnapshot = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    PipelineVersionSnapshot = table.Column<int>(type: "int", nullable: false),
                    LastActiveStageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerTeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DealKind = table.Column<int>(type: "int", nullable: false),
                    HqOutcomeKind = table.Column<int>(type: "int", nullable: true),
                    TargetExistingTenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EstimatedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false, defaultValue: "SAR"),
                    TargetCloseDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    LossReasonCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CompetitorName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    CloseNotes = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ApprovalEvidenceRef = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DirectCreateSource = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    DirectCreateRationale = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ExitChecklistJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    PrimaryContactRole = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    SolutionFitConfirmed = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_opportunities", x => x.Id);
                });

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
                    FromStageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ToStageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    FromStageLabelEnSnapshot = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    FromStageLabelArSnapshot = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ToStageLabelEnSnapshot = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ToStageLabelArSnapshot = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    FromStatus = table.Column<int>(type: "int", nullable: false),
                    ToStatus = table.Column<int>(type: "int", nullable: false),
                    TransitionKind = table.Column<int>(type: "int", nullable: false),
                    UsedStageOverride = table.Column<bool>(type: "bit", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_opportunity_stage_history", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_person_contact_refs",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrimaryAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    JobTitleSnapshot = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    DepartmentName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerTeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CommercialNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_person_contact_refs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_access",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PipelineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PrincipalKind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    PrincipalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccessLevel = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    GrantedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_pipeline_access", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipelines",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    EntityType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "deal"),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    AccessMode = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    PropertiesJson = table.Column<string>(type: "nvarchar(max)", maxLength: 16000, nullable: true),
                    TransitionsJson = table.Column<string>(type: "nvarchar(max)", maxLength: 64000, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_pipelines", x => x.Id);
                });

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
                    TargetOwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_record_manager_grants", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_tenant_settings",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BaseCurrencyCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    DefaultDealCurrencyCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    AutoConvertAmountsToBase = table.Column<bool>(type: "bit", nullable: false),
                    ShowDualCurrencyBadges = table.Column<bool>(type: "bit", nullable: false),
                    AllowUserCurrencyOverride = table.Column<bool>(type: "bit", nullable: false),
                    SnapshotExchangeRateOnDealCreation = table.Column<bool>(type: "bit", nullable: false),
                    StageGateStrictness = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RequireVerifiedContactOnProposal = table.Column<bool>(type: "bit", nullable: false),
                    RequireCloseNotesOnWin = table.Column<bool>(type: "bit", nullable: false),
                    DefaultLeadSource = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SlaLeadResponseHours = table.Column<int>(type: "int", nullable: false),
                    StalledDealThresholdDays = table.Column<int>(type: "int", nullable: false),
                    DuplicateDetectionMode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    LeadAutoAssignmentRule = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    EnableCatalogPricingQuoteHandoff = table.Column<bool>(type: "bit", nullable: false),
                    EnableVenueAcademyCommercialHandoff = table.Column<bool>(type: "bit", nullable: false),
                    AutoCreateWorkItemsOnStageMove = table.Column<bool>(type: "bit", nullable: false),
                    DefaultCommunicationChannel = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AutoSyncContactsOnConvert = table.Column<bool>(type: "bit", nullable: false),
                    CustomFieldsConfigJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DefaultDealViewMode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DefaultPipelineCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CardDensity = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    LeadVisibilityDefault = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "own"),
                    OpportunityVisibilityDefault = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "own"),
                    AccountVisibilityDefault = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "team"),
                    ContactVisibilityDefault = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "team"),
                    ActivityVisibilityDefault = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "team"),
                    DefaultInboundTeamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_tenant_settings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_user_preferences",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OverrideCurrencyCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    DefaultDealViewMode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DefaultPipelineCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CardDensity = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AutoConvertAmountsOverride = table.Column<bool>(type: "bit", nullable: true),
                    ShowDualCurrencyBadgesOverride = table.Column<bool>(type: "bit", nullable: true),
                    DailyDigestEnabled = table.Column<bool>(type: "bit", nullable: false),
                    StageMoveNotificationsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_user_preferences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IdempotencyReceipts",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    KeyHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PayloadHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Status = table.Column<short>(type: "smallint", nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsEncrypted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LeaseExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdempotencyReceipts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InboxMessages",
                schema: "crm",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HandlerName = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ProcessedOn = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxMessages", x => new { x.EventId, x.HandlerName });
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OccurredOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ProcessedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "crm_sales_activities",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OpportunityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CanonicalContactId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActivityKind = table.Column<int>(type: "int", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    BodyText = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    MetadataJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    WorkItemRefId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CommunicationRefId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ContainsPii = table.Column<bool>(type: "bit", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorDisplaySnapshot = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_sales_activities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_account_contact_refs_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "crm",
                        principalTable: "crm_account_contact_refs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_leads_LeadId",
                        column: x => x.LeadId,
                        principalSchema: "crm",
                        principalTable: "crm_leads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crm_sales_activities_crm_opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalSchema: "crm",
                        principalTable: "crm_opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_stages",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PipelineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    LabelEn = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    LabelAr = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ProbabilityPercent = table.Column<int>(type: "int", nullable: true),
                    RequiredExitFieldsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "varbinary(16)", maxLength: 16, nullable: true),
                    StatusCategory = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "in_progress"),
                    SlaTargetDays = table.Column<int>(type: "int", nullable: true),
                    CanvasX = table.Column<int>(type: "int", nullable: true),
                    CanvasY = table.Column<int>(type: "int", nullable: true),
                    PropertiesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    MigratedToStageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TriggerDealConversion = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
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
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_transitions",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PipelineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    FromStageKeysJson = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ToStageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Direction = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "forward"),
                    SourcePort = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    TargetPort = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    DomainEventKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "GenericEvent"),
                    TriggersJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PropertiesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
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
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "crm_pipeline_rules",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RuleTypeKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TitleEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TitleAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ConfigurationJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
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
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_TenantId",
                schema: "crm",
                table: "crm_account_contact_refs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_TenantId_CanonicalContactId",
                schema: "crm",
                table: "crm_account_contact_refs",
                columns: new[] { "TenantId", "CanonicalContactId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_TenantId_OwnerTeamId",
                schema: "crm",
                table: "crm_account_contact_refs",
                columns: new[] { "TenantId", "OwnerTeamId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_contact_refs_TenantId_OwnerUserId",
                schema: "crm",
                table: "crm_account_contact_refs",
                columns: new[] { "TenantId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_TenantId_OpportunityId",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[] { "TenantId", "OpportunityId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_TenantId_OpportunityId_ToStageKey_Status",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[] { "TenantId", "OpportunityId", "ToStageKey", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_APR_TEN_OPP_STG_DEC",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[] { "TenantId", "OpportunityId", "FromStageKey", "ToStageKey", "DecidedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_operation_correlations_TenantId",
                schema: "crm",
                table: "crm_contact_operation_correlations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_operation_correlations_TenantId_CanonicalContactId",
                schema: "crm",
                table: "crm_contact_operation_correlations",
                columns: new[] { "TenantId", "CanonicalContactId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_operation_correlations_TenantId_CrmEntityType_CrmEntityId",
                schema: "crm",
                table: "crm_contact_operation_correlations",
                columns: new[] { "TenantId", "CrmEntityType", "CrmEntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TenantId",
                schema: "crm",
                table: "crm_deal_contact_roles",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TenantId_OpportunityId_CanonicalContactId",
                schema: "crm",
                table: "crm_deal_contact_roles",
                columns: new[] { "TenantId", "OpportunityId", "CanonicalContactId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_deal_contact_roles_TenantId_OpportunityId_StakeholderRole",
                schema: "crm",
                table: "crm_deal_contact_roles",
                columns: new[] { "TenantId", "OpportunityId", "StakeholderRole" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_TenantId",
                schema: "crm",
                table: "crm_idempotency_receipts",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_idempotency_receipts_TenantId_OperationKey_IdempotencyKeyHash",
                schema: "crm",
                table: "crm_idempotency_receipts",
                columns: new[] { "TenantId", "OperationKey", "IdempotencyKeyHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_OWN_STG",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "OwnerUserId", "StageKey" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_LEAD_TEN_STAT_CRT",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId",
                schema: "crm",
                table: "crm_leads",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_ConvertedAccountId",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "ConvertedAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_CreatedAt",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_Email",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "Email" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_OrganizationContactId",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "OrganizationContactId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_OwnerTeamId",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "OwnerTeamId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_OwnerUserId",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_PersonContactId",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "PersonContactId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_PipelineId_StageKey",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "PipelineId", "StageKey" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TenantId_Status",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_TenantId",
                schema: "crm",
                table: "crm_legacy_origins",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_legacy_origins_TenantId_LegacyTable_LegacyId",
                schema: "crm",
                table: "crm_legacy_origins",
                columns: new[] { "TenantId", "LegacyTable", "LegacyId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_OWN",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "PipelineId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_OPP_TEN_PIPE_STG",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "PipelineId", "StageKey" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId",
                schema: "crm",
                table: "crm_opportunities",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_AccountId",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_CanonicalContactId",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "CanonicalContactId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_CurrencyCode_Status",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "CurrencyCode", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_LeadId",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "LeadId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_OwnerTeamId",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "OwnerTeamId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_OwnerUserId",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TenantId_Status_StageKey",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TenantId", "Status", "StageKey" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TenantId",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TenantId_OccurredAtUtc",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                columns: new[] { "TenantId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TenantId_OpportunityId",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                columns: new[] { "TenantId", "OpportunityId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_TenantId",
                schema: "crm",
                table: "crm_person_contact_refs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_TenantId_OwnerTeamId",
                schema: "crm",
                table: "crm_person_contact_refs",
                columns: new[] { "TenantId", "OwnerTeamId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_TenantId_OwnerUserId",
                schema: "crm",
                table: "crm_person_contact_refs",
                columns: new[] { "TenantId", "OwnerUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_TenantId_PersonContactId",
                schema: "crm",
                table: "crm_person_contact_refs",
                columns: new[] { "TenantId", "PersonContactId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_person_contact_refs_TenantId_PrimaryAccountId",
                schema: "crm",
                table: "crm_person_contact_refs",
                columns: new[] { "TenantId", "PrimaryAccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_TenantId_PipelineId",
                schema: "crm",
                table: "crm_pipeline_access",
                columns: new[] { "TenantId", "PipelineId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_TenantId_PrincipalKind_PrincipalId_PipelineId",
                schema: "crm",
                table: "crm_pipeline_access",
                columns: new[] { "TenantId", "PrincipalKind", "PrincipalId", "PipelineId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_TenantId",
                schema: "crm",
                table: "crm_pipeline_rules",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_rules_TransitionId_Category_SortOrder",
                schema: "crm",
                table: "crm_pipeline_rules",
                columns: new[] { "TransitionId", "Category", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_PipelineId_SortOrder",
                schema: "crm",
                table: "crm_pipeline_stages",
                columns: new[] { "PipelineId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_PipelineId_StageKey",
                schema: "crm",
                table: "crm_pipeline_stages",
                columns: new[] { "PipelineId", "StageKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_stages_TenantId",
                schema: "crm",
                table: "crm_pipeline_stages",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_PipelineId_ToStageKey",
                schema: "crm",
                table: "crm_pipeline_transitions",
                columns: new[] { "PipelineId", "ToStageKey" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_transitions_TenantId",
                schema: "crm",
                table: "crm_pipeline_transitions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_TenantId",
                schema: "crm",
                table: "crm_pipelines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipelines_TenantId_Key",
                schema: "crm",
                table: "crm_pipelines",
                columns: new[] { "TenantId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_TenantId",
                schema: "crm",
                table: "crm_record_manager_grants",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_record_manager_grants_TenantId_ManagerUserId_RevokedAtUtc_ExpiresAtUtc",
                schema: "crm",
                table: "crm_record_manager_grants",
                columns: new[] { "TenantId", "ManagerUserId", "RevokedAtUtc", "ExpiresAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_ACT_TEN_LEAD_OCC",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TenantId", "LeadId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CRM_ACT_TEN_OPP_OCC",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TenantId", "OpportunityId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_AccountId",
                schema: "crm",
                table: "crm_sales_activities",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_LeadId",
                schema: "crm",
                table: "crm_sales_activities",
                column: "LeadId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_OpportunityId",
                schema: "crm",
                table: "crm_sales_activities",
                column: "OpportunityId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TenantId",
                schema: "crm",
                table: "crm_sales_activities",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TenantId_AccountId",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TenantId", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TenantId_LeadId",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TenantId", "LeadId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TenantId_OccurredAtUtc",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TenantId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_sales_activities_TenantId_OpportunityId",
                schema: "crm",
                table: "crm_sales_activities",
                columns: new[] { "TenantId", "OpportunityId" });

            migrationBuilder.CreateIndex(
                name: "IX_crm_tenant_settings_TenantId",
                schema: "crm",
                table: "crm_tenant_settings",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_TenantId",
                schema: "crm",
                table: "crm_user_preferences",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_crm_user_preferences_TenantId_UserId",
                schema: "crm",
                table: "crm_user_preferences",
                columns: new[] { "TenantId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "crm",
                table: "IdempotencyReceipts",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "crm",
                table: "IdempotencyReceipts",
                columns: new[] { "TenantId", "ActorKey", "Operation", "KeyHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_crm_InboxMessages_ProcessedOn",
                schema: "crm",
                table: "InboxMessages",
                column: "ProcessedOn");

            migrationBuilder.CreateIndex(
                name: "IX_crm_OutboxMessages_ProcessedOn",
                schema: "crm",
                table: "OutboxMessages",
                column: "ProcessedOn");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "crm_approval_decisions",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_contact_operation_correlations",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_deal_contact_roles",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_idempotency_receipts",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_legacy_origins",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_opportunity_stage_history",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_person_contact_refs",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_pipeline_access",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_pipeline_rules",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_pipeline_stages",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_record_manager_grants",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_sales_activities",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_tenant_settings",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_user_preferences",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "IdempotencyReceipts",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "InboxMessages",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "OutboxMessages",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_pipeline_transitions",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_account_contact_refs",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_leads",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_opportunities",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "crm_pipelines",
                schema: "crm");
        }
    }
}
