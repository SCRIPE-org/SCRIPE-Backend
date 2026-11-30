using Academy.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class TrainingGroupCoachConfiguration : IEntityTypeConfiguration<TrainingGroupCoach>
{
    public void Configure(EntityTypeBuilder<TrainingGroupCoach> builder)
    {
        builder.ToTable("GroupCoaches");
        builder.HasKey(e => e.Id);

        builder
            .HasOne(e => e.Group)
            .WithMany(g => g.Coaches)
            .HasForeignKey(e => e.GroupId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => new { e.TenantId, e.GroupId });
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId });
    }
}
