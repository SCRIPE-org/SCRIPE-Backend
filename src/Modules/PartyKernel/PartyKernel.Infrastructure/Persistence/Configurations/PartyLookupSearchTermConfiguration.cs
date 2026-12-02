using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PartyKernel.Infrastructure.Persistence.Entities;

namespace PartyKernel.Infrastructure.Persistence.Configurations;

public sealed class PartyLookupSearchTermConfiguration
    : IEntityTypeConfiguration<PartyLookupSearchTerm>
{
    public void Configure(EntityTypeBuilder<PartyLookupSearchTerm> builder)
    {
        builder.ToTable("PartyLookupSearchTerms");
        builder.HasKey(term => new
        {
            term.PartyId,
            term.FieldKey,
            term.ProfileVersion,
            term.Term,
        });
        builder.Property(term => term.FieldKey).IsRequired().HasMaxLength(30);
        builder.Property(term => term.Term).IsRequired().HasMaxLength(12);
        builder.HasIndex(term => new
        {
            term.TenantId,
            term.PartyType,
            term.ProfileVersion,
            term.FieldKey,
            term.Term,
            term.PartyId,
        });
        builder
            .HasOne<PartyKernel.Domain.Entities.Party>()
            .WithMany()
            .HasForeignKey(term => term.PartyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
