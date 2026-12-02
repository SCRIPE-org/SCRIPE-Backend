using Academy.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class GroupMembershipConfiguration : IEntityTypeConfiguration<GroupMembership>
{
    public void Configure(EntityTypeBuilder<GroupMembership> builder)
    {
        builder.ToTable("GroupMemberships");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.TransferReason).HasMaxLength(500);
        builder.Property(e => e.RowVersion).IsRowVersion();

        builder
            .HasOne(e => e.Group)
            .WithMany(g => g.Memberships)
            .HasForeignKey(e => e.GroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(e => e.Enrollment)
            .WithMany()
            .HasForeignKey(e => e.EnrollmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(e => e.Athlete)
            .WithMany()
            .HasForeignKey(e => e.AthleteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.TenantId, e.GroupId });
        builder.HasIndex(e => new { e.TenantId, e.EnrollmentId });
        builder.HasIndex(e => new { e.TenantId, e.AthleteId });
        builder.HasIndex(e => new { e.TenantId, e.Status });
    }
}
