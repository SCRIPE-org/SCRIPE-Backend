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
    : IEntityTypeConfiguration<UserWorkspaceEntryPreference>
{
    /// <summary>
    /// Configures table mapping, non-nullable ASCII <c>ContextKey</c>, foreign keys, concurrency,
    /// and multi-DB indexes for <see cref="AdminWorkspaceEntryPreference"/>.
    /// </summary>
    public void Configure(EntityTypeBuilder<UserWorkspaceEntryPreference> builder)
    {
        builder.ToTable("user_workspace_entry_preferences");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.UserId).IsRequired();
        builder.Property(p => p.ContextKey).IsRequired().HasMaxLength(64).IsUnicode(false);
        builder.Property(p => p.WorkspaceId).IsRequired();
        builder.Property(p => p.MenuItemId).IsRequired();
        builder.Property(p => p.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder
            .HasOne(p => p.User)
            .WithMany()
            .HasForeignKey(p => p.UserId)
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
                p.UserId,
                p.ContextKey,
                p.WorkspaceId,
            })
            .IsUnique()
            .HasDatabaseName("UX_USER_WS_ENTRY_PREF");

        builder
            .HasIndex(p => new { p.UserId, p.ContextKey })
            .HasDatabaseName("IX_USR_WS_ENTRY_USR_CTX");

        builder.HasIndex(p => p.WorkspaceId).HasDatabaseName("IX_USR_WS_ENTRY_WS");
        builder.HasIndex(p => p.MenuItemId).HasDatabaseName("IX_USR_WS_ENTRY_MENU");
        builder.HasIndex(p => p.IsDeleted).HasDatabaseName("IX_USR_WS_ENTRY_DEL");
    }
}
