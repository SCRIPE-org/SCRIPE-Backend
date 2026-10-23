using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Compliance.Infrastructure.Persistence;

/// <summary>
/// Compliance module database context.
/// Owns all 11 compliance entities: regulation profiles, consent (ledger + snapshot),
/// DSR workflow, retention policies, data inventory, and compliance reports.
/// </summary>
public abstract class ComplianceDbContext : BaseDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public ComplianceDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Compliance";

    /// <summary>
    /// Dedicated schema for the Compliance module (default: "compliance").
    /// </summary>
    protected override string? Schema => base.Schema ?? "compliance";

    // ── Regulation ──────────────────────────────────────────────────────────────
    public DbSet<RegulationProfile> RegulationProfiles => Set<RegulationProfile>();
    public DbSet<ConsentPurpose> ConsentPurposes => Set<ConsentPurpose>();

    // ── Consent (append-only ledger + materialized snapshot) ───────────────────
    public DbSet<ConsentRecord> ConsentRecords => Set<ConsentRecord>();
    public DbSet<ConsentSnapshot> ConsentSnapshots => Set<ConsentSnapshot>();

    // ── Data Subject Requests ──────────────────────────────────────────────────
    public DbSet<DataSubjectRequest> DataSubjectRequests => Set<DataSubjectRequest>();
    public DbSet<DsrStatusHistory> DsrStatusHistories => Set<DsrStatusHistory>();
    public DbSet<DsrModuleExecution> DsrModuleExecutions => Set<DsrModuleExecution>();

    // ── Retention ──────────────────────────────────────────────────────────────
    public DbSet<RetentionPolicy> RetentionPolicies => Set<RetentionPolicy>();
    public DbSet<RetentionExecution> RetentionExecutions => Set<RetentionExecution>();

    // ── Data Inventory + Reports ───────────────────────────────────────────────
    public DbSet<DataInventoryItem> DataInventoryItems => Set<DataInventoryItem>();
    public DbSet<ComplianceReport> ComplianceReports => Set<ComplianceReport>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ComplianceDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
