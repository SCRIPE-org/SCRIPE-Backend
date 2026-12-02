using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrganizationCore.Infrastructure.Persistence.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Configurations;

public sealed class BranchSearchTermConfiguration : IEntityTypeConfiguration<BranchSearchTerm>
{
    public void Configure(EntityTypeBuilder<BranchSearchTerm> builder)
    {
        builder.ToTable("BranchSearchTerms");
        builder.HasKey(term => new
        {
            term.BranchId,
            term.ProfileVersion,
            term.Term,
        });
        builder.Property(term => term.Term).IsRequired().HasMaxLength(12);
        builder.HasIndex(term => new
        {
            term.TenantId,
            term.ProfileVersion,
            term.Term,
            term.BranchId,
        });
        builder
            .HasOne<OrganizationCore.Domain.Entities.Branch>()
            .WithMany()
            .HasForeignKey(term => term.BranchId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
