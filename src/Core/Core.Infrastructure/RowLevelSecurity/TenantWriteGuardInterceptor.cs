using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Scoped EF Core <see cref="SaveChangesInterceptor"/> enforcing write-side tenant isolation
/// on all tracked entities with a <see cref="Guid"/> or nullable <see cref="Guid"/> <c>TenantId</c> property.
/// Auto-stamps empty non-nullable <c>TenantId</c> values on insert, blocks cross-tenant writes,
/// and prevents silent tenant re-parenting via <c>DbSet.Update()</c>.
/// </summary>
public sealed class TenantWriteGuardInterceptor : SaveChangesInterceptor
{
    private static readonly RlsPolicyRegistry DefaultPolicyRegistry = new();

    private static readonly string[] TenantDiscriminatorPropertyNames =
    [
        "TenantId",
        "ScopedTenantId",
        "MemberTenantId",
    ];

    private readonly IRlsContextAccessor _contextAccessor;
    private readonly IOptions<RowLevelSecurityOptions> _options;
    private readonly ILogger<TenantWriteGuardInterceptor> _logger;
    private readonly RlsPolicyRegistry _policyRegistry;

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantWriteGuardInterceptor"/> class.
    /// </summary>
    public TenantWriteGuardInterceptor(
        IRlsContextAccessor contextAccessor,
        IOptions<RowLevelSecurityOptions> options,
        ILogger<TenantWriteGuardInterceptor> logger,
        RlsPolicyRegistry? policyRegistry = null
    )
    {
        _contextAccessor = contextAccessor
            ?? throw new ArgumentNullException(nameof(contextAccessor));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _policyRegistry = policyRegistry ?? DefaultPolicyRegistry;
    }

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result
    )
    {
        if (eventData.Context is not null)
        {
            ValidatePendingWrites(eventData.Context);
        }

        return base.SavingChanges(eventData, result);
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is not null)
        {
            ValidatePendingWrites(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ValidatePendingWrites(DbContext context)
    {
        var opts = _options.Value;
        if (!opts.Enabled || opts.EnforcementMode == RlsEnforcementMode.Off)
            return;

        var snapshot = _contextAccessor.Capture();

        // Explicit write-capable elevation scopes (and SeedingScope -> SystemSeeder) bypass
        // single-tenant write guards. HierarchyRead is strictly read-only and never bypasses writes.
        if (snapshot.IsBypassActive && snapshot.ElevationReason != RlsElevationReason.HierarchyRead)
            return;

        var moduleName = (context as BaseDbContext)?.ResolvedModuleName;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (
                entry.State
                is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)
            )
                continue;

            var entityName = GetSimpleEntityName(entry.Metadata.ClrType);
            _policyRegistry.TryGetSpec(entityName, moduleName, out var spec);

            if (
                spec is not null
                && !ValidateTierWritePolicy(entry, entityName, spec, snapshot, opts.EnforcementMode)
            )
            {
                continue;
            }

            var checkedSpecColumn = false;
            foreach (var propName in TenantDiscriminatorPropertyNames)
            {
                if (
                    spec?.TenantIdColumnClrName is not null
                    && string.Equals(propName, spec.TenantIdColumnClrName, StringComparison.Ordinal)
                )
                {
                    checkedSpecColumn = true;
                }

                RlsTenantWritePolicyValidator.ValidateDiscriminatorProperty(
                    entry,
                    propName,
                    spec,
                    snapshot,
                    opts.EnforcementMode,
                    _logger
                );
            }

            if (!checkedSpecColumn && !string.IsNullOrWhiteSpace(spec?.TenantIdColumnClrName))
            {
                RlsTenantWritePolicyValidator.ValidateDiscriminatorProperty(
                    entry,
                    spec.TenantIdColumnClrName,
                    spec,
                    snapshot,
                    opts.EnforcementMode,
                    _logger
                );
            }
        }
    }

    private bool ValidateTierWritePolicy(
        EntityEntry entry,
        string entityName,
        RlsEntityPolicySpec spec,
        RlsSessionContextSnapshot snapshot,
        RlsEnforcementMode mode
    )
    {
        var operation = entry.State switch
        {
            EntityState.Added => "Insert",
            EntityState.Deleted => "Delete",
            _ => "Update",
        };

        switch (spec.Tier)
        {
            case RlsTableTier.PlatformOnly:
            case RlsTableTier.PlatformGlobalWriteFenced:
                if (!snapshot.IsPlatformScope)
                {
                    RlsTenantWritePolicyValidator.HandleViolation(
                        _logger,
                        mode,
                        entityName,
                        operation,
                        snapshot.EffectiveTenantId,
                        entityTenantId: null,
                        originalEntityTenantId: null,
                        $"Write ({operation}) to {spec.Tier} entity '{entityName}' blocked outside platform scope or an audited RLS elevation scope."
                    );
                }

                return false;

            case RlsTableTier.OutboxWriteAppend:
                if (entry.State == EntityState.Added)
                {
                    if (!snapshot.IsPlatformScope && !snapshot.EffectiveTenantId.HasValue)
                    {
                        RlsTenantWritePolicyValidator.HandleViolation(
                            _logger,
                            mode,
                            entityName,
                            operation,
                            snapshot.EffectiveTenantId,
                            entityTenantId: null,
                            originalEntityTenantId: null,
                            $"Insert to OutboxWriteAppend entity '{entityName}' blocked outside an authenticated tenant, platform, or elevated scope."
                        );
                    }
                }
                else if (!snapshot.IsPlatformScope)
                {
                    RlsTenantWritePolicyValidator.HandleViolation(
                        _logger,
                        mode,
                        entityName,
                        operation,
                        snapshot.EffectiveTenantId,
                        entityTenantId: null,
                        originalEntityTenantId: null,
                        $"Non-append write ({operation}) to OutboxWriteAppend entity '{entityName}' blocked outside platform scope or an audited RLS elevation scope."
                    );
                }

                return false;

            default:
                return true;
        }
    }

    private static string GetSimpleEntityName(Type clrType)
    {
        var name = clrType.Name;
        var genericTick = name.IndexOf('`');
        return genericTick >= 0 ? name[..genericTick] : name;
    }
}
