using Communication.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Communication.Infrastructure.Persistence.Configurations;

public class ChannelConfigurationConfiguration : IEntityTypeConfiguration<ChannelConfiguration>
{
    public void Configure(EntityTypeBuilder<ChannelConfiguration> builder)
    {
        builder.ToTable("ChannelConfigurations");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Provider).IsRequired().HasMaxLength(50);
        builder.Property(c => c.TestStatus).HasMaxLength(200);

        builder.HasIndex(c => new { c.TenantId, c.Channel }).IsUnique();
    }
}
