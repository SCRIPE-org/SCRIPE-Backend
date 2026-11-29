using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for RetentionExecution records.
/// </summary>
public class RetentionExecutionConfiguration : IEntityTypeConfiguration<RetentionExecution>
{
    public void Configure(EntityTypeBuilder<RetentionExecution> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);

        builder.Ignore(x => x.Duration);

        builder
            .HasOne(x => x.RetentionPolicy)
            .WithMany(x => x.Executions)
            .HasForeignKey(x => x.RetentionPolicyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
