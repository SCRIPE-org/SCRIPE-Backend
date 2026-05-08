using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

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