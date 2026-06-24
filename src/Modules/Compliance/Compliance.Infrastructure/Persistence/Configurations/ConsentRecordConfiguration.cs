using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for ConsentRecord records.
/// </summary>
public class ConsentRecordConfiguration : IEntityTypeConfiguration<ConsentRecord>
{
    public void Configure(EntityTypeBuilder<ConsentRecord> builder)
    {
        builder.ToTable("ConsentRecords");

        builder.Property(x => x.ConsentVersion).HasMaxLength(50).IsRequired();
        builder.Property(x => x.IpAddress).HasMaxLength(45);
        builder.Property(x => x.UserAgent).HasMaxLength(500);
        builder.Property(x => x.RegulationBasis).HasMaxLength(50).IsRequired();
        builder.Property(x => x.CollectionMethod).HasMaxLength(50).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.SubjectId });
        builder.HasIndex(x => x.PurposeId);

        builder.HasOne(x => x.Purpose)
            .WithMany()
            .HasForeignKey(x => x.PurposeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}