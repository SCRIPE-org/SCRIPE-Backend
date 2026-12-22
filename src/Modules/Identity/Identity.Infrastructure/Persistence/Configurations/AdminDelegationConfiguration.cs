using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for AdminDelegation records in the identity schema.
/// </summary>
public class AdminDelegationConfiguration : IEntityTypeConfiguration<UserDelegation>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<UserDelegation> builder)
    {
        builder.ToTable("user_delegations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.DelegateDisplayName).HasMaxLength(150);
        builder.Property(x => x.DelegationType).IsRequired().HasMaxLength(64);
        builder.Property(x => x.GrantedScopesJson).HasMaxLength(2000);
        builder.Property(x => x.Justification).IsRequired().HasMaxLength(500);

        builder.HasIndex(x => x.PrincipalUserId);
        builder.HasIndex(x => x.DelegateUserId);
        builder.HasIndex(x => x.TenantId);

        builder
            .HasOne(x => x.PrincipalUser)
            .WithMany()
            .HasForeignKey(x => x.PrincipalUserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
