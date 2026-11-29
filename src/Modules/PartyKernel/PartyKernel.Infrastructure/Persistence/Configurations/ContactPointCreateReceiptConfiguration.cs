using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Infrastructure.Persistence.Configurations;

public sealed class ContactPointCreateReceiptConfiguration
    : IEntityTypeConfiguration<ContactPointCreateReceipt>
{
    public void Configure(EntityTypeBuilder<ContactPointCreateReceipt> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TenantId).IsRequired();
        builder.Property(x => x.KeyHash).IsRequired().HasMaxLength(64);
        builder.Property(x => x.RequestHash).IsRequired().HasMaxLength(64);
        builder.Property(x => x.ContactPointId).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.KeyHash }).IsUnique();
        builder.HasIndex(x => x.ContactPointId).IsUnique();
        builder
            .HasOne<ContactPoint>()
            .WithMany()
            .HasForeignKey(x => x.ContactPointId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
