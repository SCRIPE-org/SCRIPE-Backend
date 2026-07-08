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
        builder.ToTable("Medias");
        builder.HasKey(e => e.Id);

    }
}
