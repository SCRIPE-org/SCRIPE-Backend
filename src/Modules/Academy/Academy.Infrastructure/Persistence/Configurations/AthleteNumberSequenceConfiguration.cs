using Academy.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Academy.Infrastructure.Persistence.Configurations;

public sealed class AthleteNumberSequenceConfiguration
    : IEntityTypeConfiguration<AthleteNumberSequence>
{
    public void Configure(EntityTypeBuilder<AthleteNumberSequence> builder)
    {
        builder.ToTable("AthleteNumberSequences");
        builder.HasKey(e => e.TenantId);

        builder.Property(e => e.LastNumber).IsRequired();
    }
}
