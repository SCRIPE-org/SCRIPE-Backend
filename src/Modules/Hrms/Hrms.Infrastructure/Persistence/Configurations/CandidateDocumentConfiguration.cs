using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hrms.Infrastructure.Persistence.Configurations;

public class CandidateDocumentConfiguration : IEntityTypeConfiguration<CandidateDocument>
{
    public void Configure(EntityTypeBuilder<CandidateDocument> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);
        builder.HasIndex(e => e.CandidateId);
        builder.HasIndex(e => new { e.TenantId, e.CandidateId, e.DocumentType });

        builder.Property(e => e.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.DocumentMediaId)
            .IsRequired()
            .HasMaxLength(300);

        builder.Property(e => e.FileName)
            .IsRequired()
            .HasMaxLength(260);

        builder.Property(e => e.MimeType)
            .HasMaxLength(150);

        builder.Property(e => e.Notes)
            .HasMaxLength(1000);
    }
}
