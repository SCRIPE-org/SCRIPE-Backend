using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for DeviceRegistration records.
/// </summary>
public class DeviceRegistrationConfiguration : IEntityTypeConfiguration<DeviceRegistration>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<DeviceRegistration> builder)
    {
        builder.HasKey(d => d.Id);

        builder.Property(d => d.UserId).HasColumnName("AdminId");
        builder.Property(d => d.DeviceIdentifier).IsRequired().HasMaxLength(200);
        builder.Property(d => d.DeviceName).HasMaxLength(100);
        builder.Property(d => d.Platform).HasMaxLength(20);
        builder.Property(d => d.PushToken).HasMaxLength(1000);

        builder
            .HasIndex(d => new { d.TenantId, d.DeviceIdentifier })
            .IsUnique()
            .HasDatabaseName("IX_dev_regs_tenant_device");
        // Platform-scoped (TenantId IS NULL) device uniqueness is configured via EF Core in
        // IdentityDbContext.ApplyProviderSpecificIndexFilters (filtered unique index on SQL Server
        // & PostgreSQL; Oracle relies on IX_dev_regs_tenant_device plus application uniqueness checks).
        builder.HasIndex(d => d.TenantId).HasDatabaseName("IX_dev_regs_tenant_id");
        builder.HasIndex(d => d.UserId);
        builder.HasIndex(d => d.CustomerAccountId);
        builder.HasIndex(d => d.IsDeleted);

        builder
            .HasOne(d => d.User)
            .WithMany()
            .HasForeignKey(d => d.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(d => d.CustomerAccount)
            .WithMany()
            .HasForeignKey(d => d.CustomerAccountId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);

        // AdminId/UserId exclusivity (exactly one set) is enforced in the command handler,
        // not via a DB check constraint — no other entity in this codebase uses provider-specific
        // check constraints, and Identity runs across SqlServer/Oracle/PostgreSql.
    }
}
