using Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Core.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework Core configuration for <see cref="CoreSequenceCounter"/> in the <c>core</c> schema.
/// </summary>
public sealed class CoreSequenceCounterConfiguration
    : IEntityTypeConfiguration<CoreSequenceCounter>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<CoreSequenceCounter> builder)
    {
        builder.ToTable("CoreSequenceCounters");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.SequenceKey).IsRequired().HasMaxLength(128);
        builder.Property(x => x.PeriodKey).IsRequired().HasMaxLength(16);
        builder.Property(x => x.LastNumber).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();

        builder
            .HasIndex(x => new
            {
                x.TenantId,
                x.SequenceKey,
                x.PeriodKey,
            })
            .IsUnique();
    }
}
