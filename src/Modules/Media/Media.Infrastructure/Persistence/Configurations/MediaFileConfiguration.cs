using Media.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Media.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework Core configuration for the MediaFile entity.
/// </summary>
public class MediaFileConfiguration : IEntityTypeConfiguration<MediaFile>
{
    public void Configure(EntityTypeBuilder<MediaFile> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.StoragePath).HasMaxLength(1024).IsRequired();
        builder.Property(x => x.PublicUrl).HasMaxLength(2048).IsRequired();

        builder
            .HasOne(x => x.Folder)
            .WithMany()
            .HasForeignKey(x => x.FolderId)
            .OnDelete(DeleteBehavior.SetNull);

        // P-2 owner reference. 100 characters matches EntityTypeItem.Key's own width convention
        // elsewhere in the product ("hrms.staff-member" is 17), so a registered key always fits.
        builder.Property(x => x.OwnerEntityTypeKey).HasMaxLength(100);

        // Deliberately NOT a foreign key. The owning record lives in another module's DbContext, so
        // a real FK would violate the no-cross-module-FK rule this codebase enforces. Integrity is
        // maintained by IEntityReadAuthorizer at read time instead, which is stricter than an FK
        // anyway: an FK would only prove the row exists, not that this caller may see it.
        builder.HasIndex(x => x.TenantId);
        builder.HasIndex(x => x.FolderId);

        // Supports "every file attached to this record", which is what an attachments list and a
        // cascade-on-record-delete cleanup both need.
        builder.HasIndex(x => new { x.OwnerEntityTypeKey, x.OwnerEntityId });
    }
}
