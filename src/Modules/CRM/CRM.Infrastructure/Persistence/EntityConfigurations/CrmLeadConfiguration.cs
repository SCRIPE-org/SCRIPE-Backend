using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CRM.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// EF Core entity configuration for <see cref="CrmLead"/>.
/// </summary>
public class CrmLeadConfiguration : IEntityTypeConfiguration<CrmLead>
{
    public void Configure(EntityTypeBuilder<CrmLead> builder)
    {
        builder.ToTable("crm_leads");
        builder.HasKey(e => e.Id);
        builder.Ignore(e => e.DomainEvents);

        builder.Property(e => e.TenantId).IsRequired();
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.OwnerUserId });
        builder.HasIndex(e => new { e.TenantId, e.OwnerTeamId });
        builder.HasIndex(e => new { e.TenantId, e.Status });
        builder.HasIndex(e => new { e.TenantId, e.Email });
        builder.HasIndex(e => new { e.TenantId, e.CreatedAt });
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.OwnerUserId,
                e.StageKey,
            })
            .HasDatabaseName("IX_CRM_LEAD_TEN_OWN_STG");
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.Status,
                e.CreatedAt,
            })
            .HasDatabaseName("IX_CRM_LEAD_TEN_STAT_CRT");

        builder.Property(e => e.Title).HasMaxLength(200);

        builder.Property(e => e.FirstName).HasMaxLength(100);

        builder.Property(e => e.LastName).HasMaxLength(100);

        builder.Property(e => e.CompanyName).HasMaxLength(200);

        builder.Property(e => e.SubmissionCompanyName).HasMaxLength(200);

        builder.Property(e => e.SubmissionContactName).HasMaxLength(200);

        builder.Property(e => e.Email).HasMaxLength(254);

        builder.Property(e => e.SubmissionEmail).HasMaxLength(254);

        builder.Property(e => e.Phone).HasMaxLength(50);

        builder.Property(e => e.SubmissionPhone).HasMaxLength(50);

        builder.Property(e => e.SubmissionMessage).HasMaxLength(4000);

        builder.Property(e => e.Source).HasMaxLength(100);

        builder.Property(e => e.SourceCode).HasMaxLength(64);

        builder.Property(e => e.SourceReference).HasMaxLength(256);

        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10).HasDefaultValue("SAR");

        builder.Property(e => e.EstimatedValue).HasPrecision(18, 2);

        builder.Property(e => e.Notes).HasMaxLength(4000);

        builder.Property(e => e.DisqualificationReason).HasMaxLength(2000);

        builder.Property(e => e.DisqualificationReasonCode).HasMaxLength(100);

        builder.Property(e => e.QualificationNotes).HasMaxLength(2000);

        builder.Property(e => e.OrganizationContactId);
        builder.Property(e => e.PersonContactId);
        builder.Property(e => e.ConvertedAccountId);
        builder.Property(e => e.QualificationDecision);

        builder.HasIndex(e => new { e.TenantId, e.OrganizationContactId });
        builder.HasIndex(e => new { e.TenantId, e.PersonContactId });
        builder.HasIndex(e => new { e.TenantId, e.ConvertedAccountId });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.PipelineId,
            e.StageKey,
        });

        builder.Property(e => e.PipelineId);
        builder.Property(e => e.StageId);
        builder.Property(e => e.StageKey).HasMaxLength(64);
        builder.Property(e => e.StageLabelEnSnapshot).HasMaxLength(120);
        builder.Property(e => e.StageLabelArSnapshot).HasMaxLength(120);
        builder.Property(e => e.EnteredStageAtUtc);

        builder.Property(e => e.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}
