using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core configuration for <see cref="CrmApprovalDecision"/> (crm.crm_approval_decisions).
/// </summary>
public class CrmApprovalDecisionConfiguration : IEntityTypeConfiguration<CrmApprovalDecision>
{
    /// <summary>
    /// Configures table mapping, composite indexes, column constraints, and soft-delete filter.
    /// </summary>
    public void Configure(EntityTypeBuilder<CrmApprovalDecision> builder)
    {
        builder.ToTable("crm_approval_decisions");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.TenantId).IsRequired();
        builder.Property(e => e.OpportunityId).IsRequired();
        builder.Property(e => e.FromStageKey).IsRequired().HasMaxLength(64);
        builder.Property(e => e.ToStageKey).IsRequired().HasMaxLength(64);
        builder.Property(e => e.RoleKey).IsRequired().HasMaxLength(100);
        builder.Property(e => e.ApproverUserId).IsRequired();
        builder
            .Property(e => e.Status)
            .HasConversion<int>()
            .HasDefaultValue(CrmApprovalDecisionStatus.Approved)
            .HasSentinel(CrmApprovalDecisionStatus.Pending);
        builder.Property(e => e.AmountSnapshot).HasPrecision(18, 2);
        builder.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(10);
        builder.Property(e => e.DecisionNotes).HasMaxLength(2000);
        builder.Property(e => e.PayloadHash).HasMaxLength(128);
        builder.Property(e => e.DecidedAtUtc).IsRequired();

        builder.HasIndex(e => new { e.TenantId, e.OpportunityId });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.OpportunityId,
            e.ToStageKey,
            e.Status,
        });
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.OpportunityId,
                e.FromStageKey,
                e.ToStageKey,
                e.DecidedAtUtc,
            })
            .HasDatabaseName("IX_CRM_APR_TEN_OPP_STG_DEC");

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}
