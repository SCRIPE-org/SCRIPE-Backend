using Contacts.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Contacts.Infrastructure.Persistence.Configurations;

public sealed class ContactLookupSearchTermConfiguration
    : IEntityTypeConfiguration<ContactLookupSearchTerm>
{
    public void Configure(EntityTypeBuilder<ContactLookupSearchTerm> builder)
    {
        builder.HasKey(term => new
        {
            term.ContactId,
            term.FieldKey,
            term.ProfileVersion,
            term.Term,
        });
        builder.Property(term => term.FieldKey).IsRequired().HasMaxLength(30);
        builder.Property(term => term.Term).IsRequired().HasMaxLength(12);
        builder.HasIndex(term => new
        {
            term.TenantId,
            term.ContactType,
            term.ProfileVersion,
            term.FieldKey,
            term.Term,
            term.ContactId,
        });
        builder
            .HasOne<Contacts.Domain.Entities.Contact>()
            .WithMany()
            .HasForeignKey(term => term.ContactId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
