using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for DsrModuleExecution records.
/// </summary>
public class DsrModuleExecutionConfiguration : IEntityTypeConfiguration<DsrModuleExecution>
{
    public void Configure(EntityTypeBuilder<DsrModuleExecution> builder)
    {
        builder.ToTable("DsrModuleExecutions");

        builder.Property(x => x.ModuleName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);

        builder.HasIndex(x => new { x.DataSubjectRequestId, x.ModuleName }).IsUnique();

        builder.HasOne(x => x.DataSubjectRequest)
            .WithMany(x => x.ModuleExecutions)
            .HasForeignKey(x => x.DataSubjectRequestId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}