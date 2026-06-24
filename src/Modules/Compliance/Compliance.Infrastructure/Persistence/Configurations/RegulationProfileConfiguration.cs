using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration mapping rules for the RegulationProfile entity.
/// </summary>
public class RegulationProfileConfiguration : IEntityTypeConfiguration<RegulationProfile>
{
    public void Configure(EntityTypeBuilder<RegulationProfile> builder)
    {
        builder.ToTable("RegulationProfiles");

        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Jurisdiction).HasMaxLength(100);
        builder.Property(x => x.DefaultRetentionJson).HasMaxLength(2000);
        builder.Property(x => x.ReferenceUrl).HasMaxLength(500);
        builder.Property(x => x.CurrentConsentVersion).HasMaxLength(50);

        builder.HasIndex(x => x.Code).IsUnique();
    }
}