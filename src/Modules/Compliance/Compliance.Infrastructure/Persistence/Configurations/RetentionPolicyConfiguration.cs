using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for RetentionPolicy records.
/// </summary>
public class RetentionPolicyConfiguration : IEntityTypeConfiguration<RetentionPolicy>
{
    public void Configure(EntityTypeBuilder<RetentionPolicy> builder)
    {
        builder.ToTable("RetentionPolicies");

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.ExpiryAction).HasMaxLength(50).IsRequired();

        builder.HasIndex(x => x.TenantId);

        builder.HasOne(x => x.RegulationProfile)
            .WithMany()
            .HasForeignKey(x => x.RegulationProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}