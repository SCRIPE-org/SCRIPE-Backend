using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Contacts.Domain.Entities;

namespace Contacts.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public void Configure(EntityTypeBuilder<Contact> builder)
    {
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index (global tenant filter runs on every read)
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.Type).IsRequired();
        builder.Property(e => e.DisplayName).IsRequired().HasMaxLength(300);

        // App-managed GUID bytes are portable across PostgreSQL, SQL Server, and Oracle.
        // Nullable permits additive rollout for existing rows without rewriting their data.
        builder.Property(e => e.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        // A Contact can be soft-deleted once. This predicate also keeps its tenant quota usage
        // release from being applied twice by concurrent delete requests.
        builder.Property(e => e.IsDeleted).IsConcurrencyToken();
    }
}
