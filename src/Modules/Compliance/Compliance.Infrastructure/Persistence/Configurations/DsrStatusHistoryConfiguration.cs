using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for DsrStatusHistory records.
/// </summary>
public class DsrStatusHistoryConfiguration : IEntityTypeConfiguration<DsrStatusHistory>
{
    public void Configure(EntityTypeBuilder<DsrStatusHistory> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.HasIndex(x => x.TenantId).HasDatabaseName("IX_dsr_status_hist_tenant_id");

        builder
            .HasOne(x => x.DataSubjectRequest)
            .WithMany(x => x.StatusHistory)
            .HasForeignKey(x => x.DataSubjectRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
