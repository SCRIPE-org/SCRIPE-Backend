using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Academy.Domain.Entities;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class AcademyTenantSportConfiguration : IEntityTypeConfiguration<AcademyTenantSport>
{
    public void Configure(EntityTypeBuilder<AcademyTenantSport> builder)
    {
        builder.ToTable("TenantSports");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.SportId).IsRequired();
        builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(e => e.EnabledAt).IsRequired();

        builder.HasIndex(e => new { e.TenantId, e.SportId }).IsUnique();
        builder.HasIndex(e => new { e.TenantId, e.IsActive });
    }
}
