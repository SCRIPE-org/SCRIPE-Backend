using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Infrastructure.Persistence.Configurations;

public sealed class PartyOrganizationCreateReceiptConfiguration
    : IEntityTypeConfiguration<PartyOrganizationCreateReceipt>
{
    public void Configure(EntityTypeBuilder<PartyOrganizationCreateReceipt> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.KeyHash).IsRequired().HasMaxLength(64);
        builder.Property(x => x.RequestHash).IsRequired().HasMaxLength(64);
        builder.Property(x => x.PartyId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.KeyHash }).IsUnique();
        builder.HasIndex(x => x.PartyId).IsUnique();
        builder
            .HasOne<Party>()
            .WithMany()
            .HasForeignKey(x => x.PartyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
