using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Compliance.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration mapping rules for the RetentionExecution entity.
/// </summary>
public class RetentionExecutionConfiguration : IEntityTypeConfiguration<RetentionExecution>
{
    public void Configure(EntityTypeBuilder<RetentionExecution> builder)
    {
        builder.ToTable("RetentionExecutions");

        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);

        builder.Ignore(x => x.Duration);

        builder.HasOne(x => x.RetentionPolicy)
            .WithMany(x => x.Executions)
            .HasForeignKey(x => x.RetentionPolicyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}