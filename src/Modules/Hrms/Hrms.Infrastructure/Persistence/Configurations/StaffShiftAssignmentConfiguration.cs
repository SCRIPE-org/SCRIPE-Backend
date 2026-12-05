using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class StaffShiftAssignmentConfiguration : IEntityTypeConfiguration<StaffShiftAssignment>
{
    public void Configure(EntityTypeBuilder<StaffShiftAssignment> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StaffMemberId,
            e.Date,
        });

        builder.Property(e => e.Notes).HasMaxLength(1000);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.ShiftTemplate)
            .WithMany()
            .HasForeignKey(e => e.ShiftTemplateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
