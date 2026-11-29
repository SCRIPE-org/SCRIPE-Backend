using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for <see cref="AdminWorkspaceEntryPreference"/>.
/// Omits explicit schema in <see cref="RelationalEntityTypeBuilderExtensions.ToTable{TEntity}(EntityTypeBuilder{TEntity}, string)"/>
/// so <c>BaseDbContext</c> assigns <c>identity</c> (SQL Server / PostgreSQL) or <c>IDENTITY</c> (Oracle) uniformly.
/// </summary>
public class AdminWorkspaceEntryPreferenceConfiguration
    : IEntityTypeConfiguration<AdminWorkspaceEntryPreference>
{
    /// <summary>
    /// Configures table mapping, non-nullable ASCII <c>ContextKey</c>, foreign keys, concurrency,
    /// and multi-DB indexes for <see cref="AdminWorkspaceEntryPreference"/>.
    /// </summary>
    public void Configure(EntityTypeBuilder<AdminWorkspaceEntryPreference> builder)
    {
        builder.ToTable("admin_workspace_entry_preferences");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.AdminId).IsRequired();
        builder.Property(p => p.ContextKey).IsRequired().HasMaxLength(64).IsUnicode(false);
        builder.Property(p => p.WorkspaceId).IsRequired();
        builder.Property(p => p.MenuItemId).IsRequired();
        builder.Property(p => p.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder
            .HasOne(p => p.Admin)
            .WithMany()
            .HasForeignKey(p => p.AdminId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(p => p.Workspace)
            .WithMany()
            .HasForeignKey(p => p.WorkspaceId)
            .OnDelete(DeleteBehavior.NoAction);

        builder
            .HasOne(p => p.MenuItem)
            .WithMany()
            .HasForeignKey(p => p.MenuItemId)
            .OnDelete(DeleteBehavior.NoAction);

        builder
            .HasIndex(p => new
            {
                p.AdminId,
                p.ContextKey,
                p.WorkspaceId,
            })
            .IsUnique()
            .HasDatabaseName("UX_ADMIN_WS_ENTRY_PREF");

        builder
            .HasIndex(p => new { p.AdminId, p.ContextKey })
            .HasDatabaseName("IX_ADM_WS_ENTRY_ADM_CTX");

        builder.HasIndex(p => p.WorkspaceId).HasDatabaseName("IX_ADM_WS_ENTRY_WS");
        builder.HasIndex(p => p.MenuItemId).HasDatabaseName("IX_ADM_WS_ENTRY_MENU");
        builder.HasIndex(p => p.IsDeleted).HasDatabaseName("IX_ADM_WS_ENTRY_DEL");
    }
}
