using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for ConsentPurpose records.
/// </summary>
public class ConsentPurposeConfiguration : IEntityTypeConfiguration<ConsentPurpose>
{
    public void Configure(EntityTypeBuilder<ConsentPurpose> builder)
    {
        builder.ToTable("ConsentPurposes");

        builder.Property(x => x.Key).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.DescriptionAr).HasMaxLength(1000);
        builder.Property(x => x.LegalBasis).HasMaxLength(50).IsRequired();

        builder.HasIndex(x => new { x.RegulationProfileId, x.Key }).IsUnique();

        builder.HasOne(x => x.RegulationProfile)
            .WithMany(x => x.Purposes)
            .HasForeignKey(x => x.RegulationProfileId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}