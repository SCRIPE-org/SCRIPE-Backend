using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class CompensationComponentConfiguration : IEntityTypeConfiguration<CompensationComponent>
{
    public void Configure(EntityTypeBuilder<CompensationComponent> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.StaffMemberId);
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StaffMemberId,
            e.Category,
        });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StaffMemberId,
            e.Status,
        });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.StaffMemberId,
            e.EffectiveFrom,
        });

        builder.Property(e => e.Category).IsRequired();

        builder.Property(e => e.Frequency).IsRequired();

        builder.Property(e => e.Title).IsRequired().HasMaxLength(150);

        builder.Property(e => e.Code).HasMaxLength(50);

        builder.Property(e => e.Amount).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.Currency).IsRequired().HasMaxLength(10);

        builder.Property(e => e.EffectiveFrom).IsRequired();

        builder.Property(e => e.Status).IsRequired();

        builder.Property(e => e.CancellationReason).HasMaxLength(500);

        builder
            .HasOne(e => e.StaffMember)
            .WithMany()
            .HasForeignKey(e => e.StaffMemberId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
