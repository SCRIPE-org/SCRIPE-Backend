using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class StaffDocumentConfiguration : IEntityTypeConfiguration<StaffDocument>
{
    public void Configure(EntityTypeBuilder<StaffDocument> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.StaffMemberId);
        builder.HasIndex(e => new { e.TenantId, e.StaffMemberId, e.DocumentType });
        builder.HasIndex(e => new { e.TenantId, e.ExpiryDate });

        builder.Property(e => e.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.DocumentMediaId)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.FileName)
            .IsRequired()
            .HasMaxLength(260);

        builder.Property(e => e.MimeType)
            .HasMaxLength(100);

        builder.Property(e => e.Notes)
            .HasMaxLength(1000);
    }
}
