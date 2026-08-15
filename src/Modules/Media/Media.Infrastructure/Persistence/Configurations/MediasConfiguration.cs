using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Media.Domain.Entities;

namespace Media.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework Core configuration for the Medias entity.
/// </summary>
public class MediasConfiguration : IEntityTypeConfiguration<Medias>
{
    public void Configure(EntityTypeBuilder<Medias> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read) --
        // matches MediaFileConfiguration's own TenantId index.
        builder.HasIndex(e => e.TenantId);
    }
}
