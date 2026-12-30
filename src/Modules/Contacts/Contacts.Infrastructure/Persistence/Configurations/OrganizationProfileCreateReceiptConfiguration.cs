using Contacts.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Contacts.Infrastructure.Persistence.Configurations;

public sealed class OrganizationProfileCreateReceiptConfiguration
    : IEntityTypeConfiguration<OrganizationProfileCreateReceipt>
{
    public void Configure(EntityTypeBuilder<OrganizationProfileCreateReceipt> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.KeyHash).IsRequired().HasMaxLength(64);
        builder.Property(x => x.RequestHash).IsRequired().HasMaxLength(64);
        builder.Property(x => x.ContactId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.KeyHash }).IsUnique();
        builder.HasIndex(x => x.ContactId).IsUnique();
        builder
            .HasOne<Contact>()
            .WithMany()
            .HasForeignKey(x => x.ContactId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
