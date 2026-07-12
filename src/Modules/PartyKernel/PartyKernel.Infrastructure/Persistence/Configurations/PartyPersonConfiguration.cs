using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Infrastructure.Persistence.Configurations;

public class PartyPersonConfiguration : IEntityTypeConfiguration<PartyPerson>
{
    public void Configure(EntityTypeBuilder<PartyPerson> builder)
    {
        builder.ToTable("PartyPeople");
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.HasIndex(e => e.PartyId).IsUnique();
        builder.Property(e => e.PartyId)
            .IsRequired();
        builder.HasOne(e => e.PartyNavigation)
            .WithMany()
            .HasForeignKey(e => e.PartyId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Property(e => e.FirstName)
            .IsRequired()
            .HasMaxLength(150);
        builder.Property(e => e.LastName)
            .IsRequired()
            .HasMaxLength(150);
        
                
            }
}
