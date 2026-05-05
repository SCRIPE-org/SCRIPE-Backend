using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Text.Json;

namespace Compliance.Infrastructure.Persistence.Configurations;

public class ComplianceReportConfiguration : IEntityTypeConfiguration<ComplianceReport>
{
    public void Configure(EntityTypeBuilder<ComplianceReport> builder)
    {
        builder.ToTable("ComplianceReports");

        builder.Property(x => x.ReportType).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(200);
        builder.Property(x => x.FileUrl).HasMaxLength(500);
        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);

        builder.HasIndex(x => x.TenantId);
        
        builder.HasOne(x => x.RegulationProfile)
            .WithMany()
            .HasForeignKey(x => x.RegulationProfileId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class ConsentPurposeConfiguration : IEntityTypeConfiguration<ConsentPurpose>
{
    public void Configure(EntityTypeBuilder<ConsentPurpose> builder)
    {
        builder.ToTable("ConsentPurposes");

        builder.Property(x => x.Key).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.DescriptionAr).HasMaxLength(1000);
        builder.Property(x => x.LegalBasis).HasMaxLength(50).IsRequired();

        builder.HasIndex(x => new { x.RegulationProfileId, x.Key }).IsUnique();

        builder.HasOne(x => x.RegulationProfile)
            .WithMany(x => x.Purposes)
            .HasForeignKey(x => x.RegulationProfileId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ConsentRecordConfiguration : IEntityTypeConfiguration<ConsentRecord>
{
    public void Configure(EntityTypeBuilder<ConsentRecord> builder)
    {
        builder.ToTable("ConsentRecords");

        builder.Property(x => x.ConsentVersion).HasMaxLength(50).IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(45);
        builder.Property(x => x.UserAgent).HasMaxLength(500);
        builder.Property(x => x.RegulationBasis).HasMaxLength(50).IsRequired();
        builder.Property(x => x.CollectionMethod).HasMaxLength(50).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.SubjectId });
        builder.HasIndex(x => x.PurposeId);

        builder.HasOne(x => x.Purpose)
            .WithMany()
            .HasForeignKey(x => x.PurposeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ConsentSnapshotConfiguration : IEntityTypeConfiguration<ConsentSnapshot>
{
    public void Configure(EntityTypeBuilder<ConsentSnapshot> builder)
    {
        builder.ToTable("ConsentSnapshots");

        builder.Property(x => x.ConsentVersion).HasMaxLength(50).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.SubjectId, x.PurposeId }).IsUnique();

        builder.HasOne(x => x.Purpose)
            .WithMany()
            .HasForeignKey(x => x.PurposeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class DataInventoryItemConfiguration : IEntityTypeConfiguration<DataInventoryItem>
{
    public void Configure(EntityTypeBuilder<DataInventoryItem> builder)
    {
        builder.ToTable("DataInventoryItems");

        builder.Property(x => x.TenantId);
        builder.Property(x => x.ModuleName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.FieldName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Note).HasMaxLength(2000);
        builder.Property(x => x.DataCategory).HasMaxLength(100).IsRequired();
        builder.Property(x => x.LegalBasis).HasMaxLength(100).IsRequired();

        // Tenant-aware unique constraint: same field can exist across tenants,
        // but cannot be duplicated within a single tenant (or within global entries).
        builder.HasIndex(x => new { x.TenantId, x.ModuleName, x.EntityName, x.FieldName }).IsUnique();
        builder.HasIndex(x => x.TenantId);
    }
}

public class DataSubjectRequestConfiguration : IEntityTypeConfiguration<DataSubjectRequest>
{
    public void Configure(EntityTypeBuilder<DataSubjectRequest> builder)
    {
        builder.ToTable("DataSubjectRequests");

        builder.Property(x => x.SubjectEmail).HasMaxLength(255).IsRequired();
        builder.Property(x => x.Resolution).HasMaxLength(1000);
        builder.Property(x => x.ExportFileUrl).HasMaxLength(500);
        builder.Property(x => x.RequesterNotes).HasMaxLength(1000);

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.Status);

        builder.HasOne(x => x.RegulationProfile)
            .WithMany()
            .HasForeignKey(x => x.RegulationProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class DsrModuleExecutionConfiguration : IEntityTypeConfiguration<DsrModuleExecution>
{
    public void Configure(EntityTypeBuilder<DsrModuleExecution> builder)
    {
        builder.ToTable("DsrModuleExecutions");

        builder.Property(x => x.ModuleName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);

        builder.HasIndex(x => new { x.DataSubjectRequestId, x.ModuleName }).IsUnique();

        builder.HasOne(x => x.DataSubjectRequest)
            .WithMany(x => x.ModuleExecutions)
            .HasForeignKey(x => x.DataSubjectRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class DsrStatusHistoryConfiguration : IEntityTypeConfiguration<DsrStatusHistory>
{
    public void Configure(EntityTypeBuilder<DsrStatusHistory> builder)
    {
        builder.ToTable("DsrStatusHistories");

        builder.Property(x => x.Notes).HasMaxLength(1000);

        builder.HasOne(x => x.DataSubjectRequest)
            .WithMany(x => x.StatusHistory)
            .HasForeignKey(x => x.DataSubjectRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class RegulationProfileConfiguration : IEntityTypeConfiguration<RegulationProfile>
{
    public void Configure(EntityTypeBuilder<RegulationProfile> builder)
    {
        builder.ToTable("RegulationProfiles");

        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Jurisdiction).HasMaxLength(100);
        builder.Property(x => x.DefaultRetentionJson).HasMaxLength(2000);
        builder.Property(x => x.ReferenceUrl).HasMaxLength(500);
        builder.Property(x => x.CurrentConsentVersion).HasMaxLength(50);

        builder.HasIndex(x => x.Code).IsUnique();
    }
}


public class RetentionExecutionConfiguration : IEntityTypeConfiguration<RetentionExecution>
{
    public void Configure(EntityTypeBuilder<RetentionExecution> builder)
    {
        builder.ToTable("RetentionExecutions");

        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);

        builder.Ignore(x => x.Duration);

        builder.HasOne(x => x.RetentionPolicy)
            .WithMany(x => x.Executions)
            .HasForeignKey(x => x.RetentionPolicyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class RetentionPolicyConfiguration : IEntityTypeConfiguration<RetentionPolicy>
{
    public void Configure(EntityTypeBuilder<RetentionPolicy> builder)
    {
        builder.ToTable("RetentionPolicies");

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.ExpiryAction).HasMaxLength(50).IsRequired();

        builder.HasIndex(x => x.TenantId);

        builder.HasOne(x => x.RegulationProfile)
            .WithMany()
            .HasForeignKey(x => x.RegulationProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
