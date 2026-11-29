using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class CandidateConfiguration : IEntityTypeConfiguration<Candidate>
{
    public void Configure(EntityTypeBuilder<Candidate> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new { e.TenantId, e.CandidateCode }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.Status });
        builder.HasIndex(e => new { e.TenantId, e.IntendedBranchId });
        builder.HasIndex(e => new { e.TenantId, e.IntendedDepartmentId });
        builder.HasIndex(e => new { e.TenantId, e.ConvertedStaffMemberId }).IsUnique();

        builder.Property(e => e.CandidateCode)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.FullName)
            .IsRequired()
            .HasMaxLength(300);

        builder.Property(e => e.Email)
            .HasMaxLength(320);

        builder.Property(e => e.Phone)
            .HasMaxLength(50);

        builder.Property(e => e.AppliedJobTitle)
            .HasMaxLength(200);

        builder.Property(e => e.Source)
            .HasMaxLength(100);

        builder.Property(e => e.DecisionReason)
            .HasMaxLength(1000);

        builder.Property(e => e.Notes)
            .HasMaxLength(2000);

        builder.Property(e => e.RowVersion)
            .HasMaxLength(16)
            .IsConcurrencyToken();

        builder.HasMany(e => e.Interviews)
            .WithOne(i => i.Candidate)
            .HasForeignKey(i => i.CandidateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(e => e.Documents)
            .WithOne(d => d.Candidate)
            .HasForeignKey(d => d.CandidateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(e => e.Activities)
            .WithOne(a => a.Candidate)
            .HasForeignKey(a => a.CandidateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
