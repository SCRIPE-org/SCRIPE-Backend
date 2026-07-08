using Media.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Media.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework Core configuration for the MediaAccessGrant entity.
/// </summary>
public class MediaAccessGrantConfiguration : IEntityTypeConfiguration<MediaAccessGrant>
{
    public void Configure(EntityTypeBuilder<MediaAccessGrant> builder)
    {
        builder.ToTable("MediaAccessGrants");
        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.MediaFile)
            .WithMany()
            .HasForeignKey(x => x.MediaFileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.MediaFileId);
        builder.HasIndex(x => new { x.GrantedToUserId, x.MediaFileId });
    }
}
