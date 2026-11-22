using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for AdminDelegation records in the identity schema.
/// </summary>
public class AdminDelegationConfiguration : IEntityTypeConfiguration<AdminDelegation>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<AdminDelegation> builder)
    {
        builder.ToTable("admin_delegations", "identity");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.DelegateDisplayName).HasMaxLength(150);
        builder.Property(x => x.DelegationType).IsRequired().HasMaxLength(64);
        builder.Property(x => x.GrantedScopesJson).HasMaxLength(2000);
        builder.Property(x => x.Justification).IsRequired().HasMaxLength(500);

        builder.HasIndex(x => x.PrincipalAdminId);
        builder.HasIndex(x => x.DelegateAdminId);
        builder.HasIndex(x => x.TenantId);

        builder
            .HasOne(x => x.PrincipalAdmin)
            .WithMany()
            .HasForeignKey(x => x.PrincipalAdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
