using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration mapping rules for the DsrStatusHistory entity.
/// </summary>
public class DsrStatusHistoryConfiguration : IEntityTypeConfiguration<DsrStatusHistory>
{
    public void Configure(EntityTypeBuilder<DsrStatusHistory> builder)
    {
        builder.ToTable("DsrStatusHistories");

        builder.Property(x => x.Notes).HasMaxLength(1000);

        builder.HasOne(x => x.DataSubjectRequest)
            .WithMany(x => x.StatusHistory)
            .HasForeignKey(x => x.DataSubjectRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}