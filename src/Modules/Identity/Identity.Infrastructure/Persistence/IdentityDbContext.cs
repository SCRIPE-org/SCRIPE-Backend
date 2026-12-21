using System.Security.Cryptography;
using System.Text;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OpenIddict.EntityFrameworkCore.Models;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Identity module database context.
/// Inherits from <see cref="BaseDbContext"/> for soft-delete handling, audit fields,
/// concurrency token advancement, and database provider conventions across SQL Server, Oracle, and PostgreSQL.
/// </summary>
public abstract partial class IdentityDbContext
    : BaseDbContext,
        IAuditDbContext,
        INotificationDbContext
{
    /// <summary>
    /// Initializes a new instance of the <see cref="IdentityDbContext"/> class.
    /// </summary>
    public IdentityDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Identity";

    /// <summary>
    /// Dedicated schema for the Identity module (default: <c>"identity"</c>).
    /// </summary>
    protected override string? Schema => base.Schema ?? "identity";

    /// <summary>
    /// Configures entity relationships, indexes, OpenIddict stores, tenant filters, and concurrency tokens.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ApplyTenantFilters(modelBuilder);
        ConfigureIndexes(modelBuilder);
        ApplyProviderSpecificIndexFilters(modelBuilder);
        ConfigureRelationships(modelBuilder);
        ConfigureConcurrencyAwareEntities(modelBuilder);

        modelBuilder.UseOpenIddict();

        if (Database.IsOracle())
        {
            ConfigureOracleOpenIddictClobs(modelBuilder);
        }
    }

    private static void ConfigureRelationships(ModelBuilder modelBuilder)
    {
        modelBuilder
            .Entity<Tenant>()
            .HasOne(t => t.Settings)
            .WithOne(s => s.Tenant)
            .HasForeignKey<TenantSettings>(s => s.TenantId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<SettingsAuditLog>(entity =>
        {
            entity
                .HasOne(a => a.Tenant)
                .WithMany()
                .HasForeignKey(a => a.TenantId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasOne(a => a.ChangedByAdmin)
                .WithMany()
                .HasForeignKey(a => a.ChangedByAdminId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<ExternalLogin>(entity =>
        {
            entity
                .HasOne(e => e.Admin)
                .WithMany()
                .HasForeignKey(e => e.AdminId)
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasOne(e => e.CustomerAccount)
                .WithMany()
                .HasForeignKey(e => e.CustomerAccountId)
                .OnDelete(DeleteBehavior.Cascade);

            entity
                .HasOne(e => e.IdentityProvider)
                .WithMany(ip => ip.ExternalLogins)
                .HasForeignKey(e => e.IdentityProviderId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<IdentityProvider>(entity =>
        {
            entity
                .HasOne(ip => ip.Tenant)
                .WithMany()
                .HasForeignKey(ip => ip.TenantId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OAuthApplication>(entity =>
        {
            entity
                .HasOne(oa => oa.Tenant)
                .WithMany()
                .HasForeignKey(oa => oa.TenantId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureOracleOpenIddictClobs(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OpenIddictEntityFrameworkCoreToken>(entity =>
        {
            entity.Property(e => e.Payload).HasColumnType("NCLOB");
            entity.Property(e => e.Properties).HasColumnType("NCLOB");
        });

        modelBuilder.Entity<OpenIddictEntityFrameworkCoreApplication>(entity =>
        {
            entity.Property(e => e.Properties).HasColumnType("NCLOB");
            entity.Property(e => e.RedirectUris).HasColumnType("NCLOB");
            entity.Property(e => e.PostLogoutRedirectUris).HasColumnType("NCLOB");
            entity.Property(e => e.Permissions).HasColumnType("NCLOB");
            entity.Property(e => e.Requirements).HasColumnType("NCLOB");
        });

        modelBuilder.Entity<OpenIddictEntityFrameworkCoreAuthorization>(entity =>
        {
            entity.Property(e => e.Properties).HasColumnType("NCLOB");
            entity.Property(e => e.Scopes).HasColumnType("NCLOB");
        });

        modelBuilder.Entity<OpenIddictEntityFrameworkCoreScope>(entity =>
        {
            entity.Property(e => e.Properties).HasColumnType("NCLOB");
            entity.Property(e => e.Resources).HasColumnType("NCLOB");
        });
    }

    private static void ConfigureConcurrencyAwareEntities(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(IConcurrencyAwareEntity).IsAssignableFrom(entityType.ClrType))
                continue;

            var rowVersion = entityType.FindProperty(nameof(IConcurrencyAwareEntity.RowVersion));
            if (rowVersion?.ClrType == typeof(byte[]))
            {
                rowVersion.SetMaxLength(16);
                rowVersion.IsConcurrencyToken = true;
                rowVersion.ValueGenerated = ValueGenerated.Never;
            }
        }
    }

    /// <summary>
    /// Hashes pending refresh tokens and persists all tracked changes asynchronously.
    /// </summary>
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        HashRefreshTokensInTracker();
        return base.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Hashes pending refresh tokens and persists all tracked changes synchronously.
    /// </summary>
    public override int SaveChanges()
    {
        HashRefreshTokensInTracker();
        return base.SaveChanges();
    }

    private void HashRefreshTokensInTracker()
    {
        var entries = ChangeTracker
            .Entries<RefreshToken>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified)
            .ToList();

        foreach (var entry in entries)
        {
            var entity = entry.Entity;
            if (entry.State == EntityState.Added || entry.Property(x => x.Token).IsModified)
            {
                entity.Token = HashToken(entity.Token);
            }

            if (
                entity.ReplacedByToken != null
                && (
                    entry.State == EntityState.Added
                    || entry.Property(x => x.ReplacedByToken).IsModified
                )
            )
            {
                entity.ReplacedByToken = HashToken(entity.ReplacedByToken);
            }
        }
    }

    private static string HashToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return token;

        if (
            token.Length == 64
            && token.All(c =>
                (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')
            )
        )
        {
            return token.ToLowerInvariant();
        }

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
