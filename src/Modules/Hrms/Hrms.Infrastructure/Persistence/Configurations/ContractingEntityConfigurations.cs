using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public sealed class HrmsProjectConfiguration : IEntityTypeConfiguration<HrmsProject>
{
    public void Configure(EntityTypeBuilder<HrmsProject> builder)
    {
        builder.ToTable("hrms_projects");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.Code }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.Status });
        builder.HasIndex(e => e.BranchId);

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.NameAr).HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(1000);
        builder.Property(e => e.ClientName).HasMaxLength(200);
        builder.Property(e => e.ContractReference).HasMaxLength(100);
        builder.Property(e => e.BudgetAmount).HasPrecision(18, 2);
        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10);

        builder
            .HasOne(e => e.ProjectManager)
            .WithMany()
            .HasForeignKey(e => e.ProjectManagerStaffId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class ConstructionSiteConfiguration : IEntityTypeConfiguration<ConstructionSite>
{
    public void Configure(EntityTypeBuilder<ConstructionSite> builder)
    {
        builder.ToTable("construction_sites");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.Code }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.ProjectId });
        builder.HasIndex(e => new { e.TenantId, e.Status });

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.NameAr).HasMaxLength(200);
        builder.Property(e => e.Address).HasMaxLength(500);
        builder.Property(e => e.City).HasMaxLength(100);
        builder.Property(e => e.Latitude).HasPrecision(9, 6);
        builder.Property(e => e.Longitude).HasPrecision(9, 6);
        builder.Property(e => e.TimeZone).IsRequired().HasMaxLength(64);

        builder
            .HasOne(e => e.Project)
            .WithMany(p => p.Sites)
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.SiteSupervisor)
            .WithMany()
            .HasForeignKey(e => e.SiteSupervisorStaffId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class ProjectStaffAssignmentConfiguration
    : IEntityTypeConfiguration<ProjectStaffAssignment>
{
    public void Configure(EntityTypeBuilder<ProjectStaffAssignment> builder)
    {
        builder.ToTable("project_staff_assignments");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.ProjectId });
        builder.HasIndex(e => new { e.TenantId, e.ConstructionSiteId });
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId });

        builder.Property(e => e.RoleOnProject).HasMaxLength(150);
        builder.Property(e => e.AllocationPercentage).HasPrecision(5, 2);
        builder.Property(e => e.Notes).HasMaxLength(500);

        builder
            .HasOne(e => e.Project)
            .WithMany(p => p.Assignments)
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.ConstructionSite)
            .WithMany(s => s.Assignments)
            .HasForeignKey(e => e.ConstructionSiteId)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DailyWageAttendanceEntryConfiguration
    : IEntityTypeConfiguration<DailyWageAttendanceEntry>
{
    public void Configure(EntityTypeBuilder<DailyWageAttendanceEntry> builder)
    {
        builder.ToTable("daily_wage_attendance_entries");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId, e.WorkDate, e.ProjectId });
        builder.HasIndex(e => new { e.TenantId, e.Status });
        builder.HasIndex(e => new { e.TenantId, e.PayrollRunId });

        builder.Property(e => e.PayableUnits).HasPrecision(6, 2);
        builder.Property(e => e.DailyRate).HasPrecision(18, 2);
        builder.Property(e => e.OvertimeUnits).HasPrecision(6, 2);
        builder.Property(e => e.OvertimeRate).HasPrecision(18, 2);
        builder.Property(e => e.TotalAmount).HasPrecision(18, 2);
        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10);
        builder.Property(e => e.ApprovedBy).HasMaxLength(150);
        builder.Property(e => e.RejectionReason).HasMaxLength(500);
        builder.Property(e => e.SubcontractorName).HasMaxLength(150);
        builder.Property(e => e.MusterBatchRef).HasMaxLength(80);
        builder.Property(e => e.Notes).HasMaxLength(500);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.Project)
            .WithMany()
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasOne(e => e.ConstructionSite)
            .WithMany()
            .HasForeignKey(e => e.ConstructionSiteId)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasOne(e => e.AttendanceRecord)
            .WithMany()
            .HasForeignKey(e => e.AttendanceRecordId)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasOne(e => e.PayrollRun)
            .WithMany()
            .HasForeignKey(e => e.PayrollRunId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class ProjectLabourCostBatchConfiguration
    : IEntityTypeConfiguration<ProjectLabourCostBatch>
{
    public void Configure(EntityTypeBuilder<ProjectLabourCostBatch> builder)
    {
        builder.ToTable("project_labour_cost_batches");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.PayrollRunId }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.PayrollPeriodId });

        builder.Property(e => e.TotalPayrollCost).HasPrecision(18, 2);
        builder.Property(e => e.TotalAllocatedCost).HasPrecision(18, 2);
        builder.Property(e => e.TotalUnallocatedCost).HasPrecision(18, 2);
        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10);
        builder.Property(e => e.GeneratedBy).HasMaxLength(150);
        builder.Property(e => e.FinalizedBy).HasMaxLength(150);
        builder.Property(e => e.Notes).HasMaxLength(500);

        builder
            .HasOne(e => e.PayrollRun)
            .WithMany()
            .HasForeignKey(e => e.PayrollRunId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.PayrollPeriod)
            .WithMany()
            .HasForeignKey(e => e.PayrollPeriodId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasMany(e => e.Lines)
            .WithOne(l => l.Batch)
            .HasForeignKey(l => l.BatchId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ProjectLabourCostLineConfiguration
    : IEntityTypeConfiguration<ProjectLabourCostLine>
{
    public void Configure(EntityTypeBuilder<ProjectLabourCostLine> builder)
    {
        builder.ToTable("project_labour_cost_lines");
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.BatchId });
        builder.HasIndex(e => new { e.TenantId, e.ProjectId });
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId });

        builder.Property(e => e.AllocationRatio).HasPrecision(9, 6);
        builder.Property(e => e.WorkDaysOrUnits).HasPrecision(10, 2);
        builder.Property(e => e.GrossWageAmount).HasPrecision(18, 2);
        builder.Property(e => e.EmployerSocialInsuranceAmount).HasPrecision(18, 2);
        builder.Property(e => e.TotalAllocatedAmount).HasPrecision(18, 2);
        builder.Property(e => e.Notes).HasMaxLength(500);

        builder
            .HasOne(e => e.PayrollEmployeeResult)
            .WithMany()
            .HasForeignKey(e => e.PayrollEmployeeResultId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.Project)
            .WithMany()
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.SetNull);

        builder
            .HasOne(e => e.ConstructionSite)
            .WithMany()
            .HasForeignKey(e => e.ConstructionSiteId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
