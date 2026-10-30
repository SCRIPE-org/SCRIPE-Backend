using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Academy.Domain.Entities;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class ProgramOfferingConfiguration : IEntityTypeConfiguration<ProgramOffering>
{
    public void Configure(EntityTypeBuilder<ProgramOffering> builder)
    {
        builder.ToTable("Offerings", "academy");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.NameEn).IsRequired().HasMaxLength(150);
        builder.Property(e => e.NameAr).IsRequired().HasMaxLength(150);
        builder.Property(e => e.RowVersion).IsRowVersion();

        builder.HasIndex(e => new { e.TenantId, e.BranchId });
        builder.HasIndex(e => new { e.TenantId, e.SeasonId });
        builder.HasIndex(e => new { e.TenantId, e.ProgramId });
    }
}
