using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Persistence;

/// <summary>
/// CRM module database context.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// </summary>
public abstract class CRMDbContext : BaseDbContext
{
    public CRMDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// Gets the ambient tenant identifier resolved from the current user context.
    /// </summary>
    public Guid? AmbientTenantId => CurrentTenantId;

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "CRM";

    /// <summary>
    /// Dedicated schema for the CRM module (default: "crm", honoring provider uppercase override on Oracle).
    /// </summary>
    protected override string? Schema => base.Schema ?? "crm";

    /// <summary>
    /// ADR-011 assigns module provider migrations ownership of the shared Outbox/Inbox entities
    /// mapped by BaseDbContext. Keep this enabled for every generated module context.
    /// </summary>
    protected override bool IncludeOutboxInMigrations => true;

    // Foundation DbSets
    public DbSet<CrmLead> Leads => Set<CrmLead>();
    public DbSet<CrmOpportunity> Opportunities => Set<CrmOpportunity>();
    public DbSet<CrmOpportunityStageHistory> OpportunityStageHistory =>
        Set<CrmOpportunityStageHistory>();
    public DbSet<CrmAccountContactRef> AccountContactRefs => Set<CrmAccountContactRef>();
    public DbSet<CrmPersonContactRef> PersonContactRefs => Set<CrmPersonContactRef>();
    public DbSet<CrmPipeline> Pipelines => Set<CrmPipeline>();
    public DbSet<CrmPipelineStage> PipelineStages => Set<CrmPipelineStage>();
    public DbSet<CrmPipelineTransition> PipelineTransitions => Set<CrmPipelineTransition>();
    public DbSet<CrmPipelineRule> PipelineRules => Set<CrmPipelineRule>();
    public DbSet<CrmPipelineAccess> PipelineAccessEntries => Set<CrmPipelineAccess>();
    public DbSet<CrmApprovalDecision> ApprovalDecisions => Set<CrmApprovalDecision>();
    public DbSet<CrmDealContactRole> DealContactRoles => Set<CrmDealContactRole>();
    public DbSet<CrmRecordManagerGrant> RecordManagerGrants => Set<CrmRecordManagerGrant>();
    public new DbSet<CrmIdempotencyReceipt> IdempotencyReceipts => Set<CrmIdempotencyReceipt>();
    public DbSet<CrmContactOperationCorrelation> ContactCorrelations =>
        Set<CrmContactOperationCorrelation>();
    public DbSet<CrmLegacyOrigin> LegacyOrigins => Set<CrmLegacyOrigin>();
    public DbSet<CrmSalesActivity> SalesActivities => Set<CrmSalesActivity>();
    public DbSet<CrmTenantSettings> TenantSettings => Set<CrmTenantSettings>();
    public DbSet<CrmUserPreferenceSettings> UserPreferences => Set<CrmUserPreferenceSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CRMDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
