using CustomFields.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomFields.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class FieldGroupConfiguration : IEntityTypeConfiguration<FieldGroup>
{
    public void Configure(EntityTypeBuilder<FieldGroup> builder)
    {
        builder.HasKey(g => g.Id);

        builder.Property(g => g.EntityTypeKey).IsRequired().HasMaxLength(100);

        // EXPAND PHASE (Wave 6 row 6.5).
        //
        // The generated migration is NOT NULL with an empty-string default -- EF derives requiredness
        // from the non-nullable CLR type, so omitting IsRequired() here changes nothing. That is fine,
        // and arguably better than a nullable column: the UNSET marker is "" rather than NULL, the
        // backfill treats empty as unset, and the create request's regex (^[a-z][a-z0-9_]*$) makes ""
        // unreachable for any new row.
        //
        // What is genuinely deferred is the UNIQUE INDEX below, because every pre-existing row shares
        // the "" default and a unique index would reject them.
        //
        // Sequence: this migration -> BackfillFieldGroupStableKeysCommand -> the contract migration
        // that adds the index. Applying the contract step first fails on the duplicate ""s, which is
        // the correct failure: the alternative is an index that silently permits duplicates.
        builder.Property(g => g.StableKey).HasMaxLength(100);
        builder.Property(g => g.LabelEn).IsRequired().HasMaxLength(200);
        builder.Property(g => g.LabelAr).HasMaxLength(200);

        builder.Property(g => g.ConcurrencyStamp).IsConcurrencyToken();

        // Global tenant filter runs on every read -- same convention as CustomFieldConfiguration.
        builder.HasIndex(g => g.TenantId);

        // Wave 6 row 6.5: the natural key this table shipped without. Exact shape of
        // FieldDefinitionConfiguration's unique triple -- a group is scoped to one entity type, so the
        // entity type has to be in the key or two entity types could not reuse a key like "contact".
        //
        // This REPLACES the previous non-unique (TenantId, EntityTypeKey) index rather than joining
        // it: that index is a strict prefix of this one, so GetByEntityTypeAsync is still served and
        // keeping both would only add write cost.
        //
        // NOT sufficient on its own. TenantId is nullable, so this index is auto-filtered to
        // "TenantId IS NOT NULL" on SqlServer and Oracle and NULL-distinct on PostgreSql -- meaning
        // platform-global groups get NO database protection on any provider. The application-level
        // guard in CreateFieldGroupCommandHandler is the real enforcement for those; this index is
        // the backstop for tenant-owned rows.
        //
        // CONTRACT PHASE (this migration). Safe to GENERATE unconditionally -- add-migration only
        // diffs the model against the last snapshot, it never touches a live database. It is NOT
        // safe to APPLY (scripe db update / dotnet ef database update) until
        // BackfillFieldGroupStableKeysCommand has run in every environment this migration will run
        // against: every pre-existing row still carrying the "" default would collide against this
        // index and the apply would fail. See this migration's own file header for the explicit
        // apply-order warning.
        builder
            .HasIndex(g => new
            {
                g.TenantId,
                g.EntityTypeKey,
                g.StableKey,
            })
            .IsUnique();
    }
}
