using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class CompensationRecordConfiguration : IEntityTypeConfiguration<CompensationRecord>
{
    public void Configure(EntityTypeBuilder<CompensationRecord> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.StaffMemberId);
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StaffMemberId,
            e.EffectiveFrom,
        });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StaffMemberId,
            e.IsActive,
        });

        builder.Property(e => e.WageBasis).IsRequired();

        builder.Property(e => e.BaseRate).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10);

        builder.Property(e => e.EffectiveFrom).IsRequired();

        builder.Property(e => e.ChangeReason).HasMaxLength(250);

        builder.Property(e => e.Notes).HasMaxLength(2000);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.SourceContract)
            .WithMany()
            .HasForeignKey(e => e.SourceContractId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
