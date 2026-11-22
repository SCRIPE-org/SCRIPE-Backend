using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for <see cref="RoleWorkspaceEntryPolicy"/>.
/// Omits explicit schema in <see cref="RelationalEntityTypeBuilderExtensions.ToTable{TEntity}(EntityTypeBuilder{TEntity}, string)"/>
/// so <c>BaseDbContext</c> assigns <c>identity</c> (SQL Server / PostgreSQL) or <c>IDENTITY</c> (Oracle) uniformly.
/// </summary>
public class RoleWorkspaceEntryPolicyConfiguration
    : IEntityTypeConfiguration<RoleWorkspaceEntryPolicy>
{
    /// <summary>
    /// Configures table mapping, foreign keys, optimistic concurrency, and indexes for
    /// <see cref="RoleWorkspaceEntryPolicy"/>.
    /// </summary>
    public void Configure(EntityTypeBuilder<RoleWorkspaceEntryPolicy> builder)
    {
        builder.ToTable("role_workspace_entry_policies");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.RoleId).IsRequired();
        builder.Property(p => p.WorkspaceId).IsRequired();
        builder.Property(p => p.MenuItemId).IsRequired();
        builder.Property(p => p.IsEnforced).IsRequired().HasDefaultValue(false);
        builder.Property(p => p.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder
            .HasOne(p => p.Role)
            .WithMany()
            .HasForeignKey(p => p.RoleId)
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
            .HasIndex(p => new { p.RoleId, p.WorkspaceId })
            .IsUnique()
            .HasDatabaseName("UX_ROLE_WS_ENTRY_POL");

        builder.HasIndex(p => p.RoleId).HasDatabaseName("IX_ROLE_WS_ENTRY_ROLE");
        builder.HasIndex(p => p.WorkspaceId).HasDatabaseName("IX_ROLE_WS_ENTRY_WS");
        builder.HasIndex(p => p.MenuItemId).HasDatabaseName("IX_ROLE_WS_ENTRY_MENU");
        builder.HasIndex(p => p.IsDeleted).HasDatabaseName("IX_ROLE_WS_ENTRY_DEL");
    }
}
