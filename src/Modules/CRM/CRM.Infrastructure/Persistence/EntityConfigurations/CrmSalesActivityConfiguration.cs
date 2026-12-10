using CRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmSalesActivity"/>.
/// </summary>
public class CrmSalesActivityConfiguration : IEntityTypeConfiguration<CrmSalesActivity>
{
    public void Configure(EntityTypeBuilder<CrmSalesActivity> builder)
    {
        builder.ToTable("crm_sales_activities");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.LeadId });
        builder.HasIndex(e => new { e.TenantId, e.AccountId });
        builder.HasIndex(e => new { e.TenantId, e.OpportunityId });
        builder.HasIndex(e => new { e.TenantId, e.OccurredAtUtc });
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.OpportunityId,
                e.OccurredAtUtc,
            })
            .HasDatabaseName("IX_CRM_ACT_TEN_OPP_OCC");
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.LeadId,
                e.OccurredAtUtc,
            })
            .HasDatabaseName("IX_CRM_ACT_TEN_LEAD_OCC");

        builder.Property(e => e.Summary).IsRequired().HasMaxLength(500);

        builder.Property(e => e.BodyText).HasMaxLength(4000);

        builder.Property(e => e.MetadataJson).HasMaxLength(4000);

        builder.Property(e => e.ActorDisplaySnapshot).IsRequired().HasMaxLength(200);

        builder.Property(e => e.ActivityKind).IsRequired();

        builder
            .HasOne(e => e.Lead)
            .WithMany()
            .HasForeignKey(e => e.LeadId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.Account)
            .WithMany()
            .HasForeignKey(e => e.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.Opportunity)
            .WithMany()
            .HasForeignKey(e => e.OpportunityId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
