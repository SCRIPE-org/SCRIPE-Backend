using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.Exceptions;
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
    /// <param name="contextAccessor">Accessor resolving the ambient RLS session context snapshot.</param>
    /// <param name="options">Configured Row-Level Security enforcement options.</param>
    /// <param name="logger">Structured logger for audit and violation diagnostics.</param>
    /// <param name="policyRegistry">Optional declarative entity RLS policy registry (defaults to canonical registry).</param>
    public TenantWriteGuardInterceptor(
        IRlsContextAccessor contextAccessor,
        IOptions<RowLevelSecurityOptions> options,
        ILogger<TenantWriteGuardInterceptor> logger,
        RlsPolicyRegistry? policyRegistry = null
    )
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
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
        {
            return;
        }

        var snapshot = _contextAccessor.Capture();

        // Explicit write-capable elevation scopes (and SeedingScope -> SystemSeeder) bypass
        // single-tenant write guards. HierarchyRead is strictly read-only and never bypasses writes.
        if (
            snapshot.IsBypassActive
            && snapshot.ElevationReason != RlsElevationReason.HierarchyRead
        )
        {
            return;
        }

        var moduleName = (context as BaseDbContext)?.ResolvedModuleName;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            var entityName = GetSimpleEntityName(entry.Metadata.ClrType);
            _policyRegistry.TryGetSpec(entityName, moduleName, out var spec);

            if (spec is not null && !ValidateTierWritePolicy(entry, entityName, spec, snapshot, opts.EnforcementMode))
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

                ValidateTenantDiscriminatorProperty(
                    entry,
                    propName,
                    spec,
                    snapshot,
                    opts.EnforcementMode
                );
            }

            if (
                !checkedSpecColumn
                && !string.IsNullOrWhiteSpace(spec?.TenantIdColumnClrName)
            )
            {
                ValidateTenantDiscriminatorProperty(
                    entry,
                    spec.TenantIdColumnClrName,
                    spec,
                    snapshot,
                    opts.EnforcementMode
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
                    HandleViolation(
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
                        HandleViolation(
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
                    HandleViolation(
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

    private void ValidateTenantDiscriminatorProperty(
        EntityEntry entry,
        string propName,
        RlsEntityPolicySpec? spec,
        RlsSessionContextSnapshot snapshot,
        RlsEnforcementMode mode
    )
    {
        var tenantIdProperty = entry.Metadata.FindProperty(propName);
        if (tenantIdProperty is null)
        {
            return;
        }

        var clrType = tenantIdProperty.ClrType;
        if (clrType != typeof(Guid) && clrType != typeof(Guid?))
        {
            return;
        }

        var isNullable = clrType == typeof(Guid?);
        var isPlatformSentinelEntity =
            propName == "TenantId"
            && (
                spec?.PlatformEmptyGuidScoped == true
                || IsPlatformSentinelInfrastructureEntity(entry.Entity)
            );
        var allowHomeTenantMatch =
            propName is "ScopedTenantId" or "MemberTenantId"
            || (
                spec?.AllowSovereignHomeTenant == true
                && string.Equals(
                    propName,
                    spec.TenantIdColumnClrName ?? "TenantId",
                    StringComparison.Ordinal
                )
            );

        if (entry.State == EntityState.Added)
        {
            ValidateAddedEntry(
                entry,
                tenantIdProperty.Name,
                isNullable,
                isPlatformSentinelEntity,
                allowHomeTenantMatch,
                snapshot,
                mode
            );
        }
        else
        {
            ValidateModifiedOrDeletedEntry(
                entry,
                tenantIdProperty.Name,
                isPlatformSentinelEntity,
                allowHomeTenantMatch,
                snapshot,
                mode
            );
        }
    }

    private static string GetSimpleEntityName(Type clrType)
    {
        var name = clrType.Name;
        var genericTick = name.IndexOf('`');
        return genericTick >= 0 ? name[..genericTick] : name;
    }

    private void ValidateAddedEntry(
        EntityEntry entry,
        string propertyName,
        bool isNullable,
        bool isPlatformSentinelEntity,
        bool allowHomeTenantMatch,
        RlsSessionContextSnapshot snapshot,
        RlsEnforcementMode mode
    )
    {
        var entityName = entry.Metadata.ClrType.Name;
        var propertyEntry = entry.Property(propertyName);
        var currentValue = ReadGuidValue(propertyEntry.CurrentValue);

        // Platform infrastructure rows (ModuleIdempotencyReceipt, CoreSequenceCounter) explicitly
        // use Guid.Empty to represent platform/tenantless rows ONLY under platform scope or explicit bypass.
        if (isPlatformSentinelEntity && currentValue == Guid.Empty)
        {
            if (snapshot.IsPlatformScope || snapshot.IsBypassActive)
            {
                return;
            }

            HandleViolation(
                mode,
                entityName,
                "Insert",
                snapshot.EffectiveTenantId,
                currentValue,
                originalEntityTenantId: null,
                $"Platform sentinel insert (TenantId=Guid.Empty) blocked for '{entityName}' outside platform scope or audited elevation."
            );
            return;
        }

        if (!isNullable)
        {
            if (currentValue is null || currentValue.Value == Guid.Empty)
            {
                if (snapshot.EffectiveTenantId.HasValue)
                {
                    propertyEntry.CurrentValue = snapshot.EffectiveTenantId.Value;
                    return;
                }

                HandleViolation(
                    mode,
                    entityName,
                    "Insert",
                    snapshot.EffectiveTenantId,
                    currentValue,
                    originalEntityTenantId: null,
                    $"Cannot insert tenant-scoped entity '{entityName}' with empty {propertyName} outside a tenant context."
                );
                return;
            }

            if (!MatchesActorTenant(currentValue.Value, snapshot, allowHomeTenantMatch))
            {
                HandleViolation(
                    mode,
                    entityName,
                    "Insert",
                    snapshot.EffectiveTenantId,
                    currentValue,
                    originalEntityTenantId: null,
                    $"Cross-tenant insert blocked for '{entityName}': entity {propertyName} '{currentValue}' does not match actor EffectiveTenantId '{snapshot.EffectiveTenantId}'."
                );
            }

            return;
        }

        // Nullable Guid? tenant discriminator entity
        if (snapshot.EffectiveTenantId.HasValue)
        {
            if (
                !currentValue.HasValue
                || currentValue.Value == Guid.Empty
                || !MatchesActorTenant(currentValue.Value, snapshot, allowHomeTenantMatch)
            )
            {
                HandleViolation(
                    mode,
                    entityName,
                    "Insert",
                    snapshot.EffectiveTenantId,
                    currentValue,
                    originalEntityTenantId: null,
                    $"Cross-tenant or global insert blocked for '{entityName}': tenant-scoped actor '{snapshot.EffectiveTenantId}' cannot insert entity with {propertyName} '{currentValue?.ToString() ?? "null"}'."
                );
            }

            return;
        }

        if (snapshot.IsPlatformScope)
        {
            if (currentValue.HasValue && currentValue.Value != Guid.Empty)
            {
                HandleViolation(
                    mode,
                    entityName,
                    "Insert",
                    snapshot.EffectiveTenantId,
                    currentValue,
                    originalEntityTenantId: null,
                    $"Platform-scoped actor without tenant drill-down cannot insert '{entityName}' for foreign {propertyName} '{currentValue}'."
                );
            }

            return;
        }

        HandleViolation(
            mode,
            entityName,
            "Insert",
            snapshot.EffectiveTenantId,
            currentValue,
            originalEntityTenantId: null,
            $"Unauthenticated or unscoped insert blocked for '{entityName}' with {propertyName} '{currentValue?.ToString() ?? "null"}'."
        );
    }

    private void ValidateModifiedOrDeletedEntry(
        EntityEntry entry,
        string propertyName,
        bool isPlatformSentinelEntity,
        bool allowHomeTenantMatch,
        RlsSessionContextSnapshot snapshot,
        RlsEnforcementMode mode
    )
    {
        var entityName = entry.Metadata.ClrType.Name;
        var operation = entry.State == EntityState.Deleted ? "Delete" : "Update";
        var propertyEntry = entry.Property(propertyName);
        var originalValue = ReadGuidValue(propertyEntry.OriginalValue);
        var currentValue = ReadGuidValue(propertyEntry.CurrentValue);

        // Guard 1: Prevent cross-tenant re-parenting (including via DbSet.Update()).
        if (originalValue != currentValue)
        {
            HandleViolation(
                mode,
                entityName,
                "ReParent",
                snapshot.EffectiveTenantId,
                currentValue,
                originalValue,
                $"Cross-tenant re-parenting blocked for '{entityName}': cannot change {propertyName} from '{originalValue?.ToString() ?? "null"}' to '{currentValue?.ToString() ?? "null"}' without an explicit elevation scope."
            );
            return;
        }

        // Platform sentinel infrastructure rows (Guid.Empty) remain writable ONLY for platform scope or audited bypass.
        if (isPlatformSentinelEntity && originalValue == Guid.Empty)
        {
            if (snapshot.IsPlatformScope || snapshot.IsBypassActive)
            {
                return;
            }

            HandleViolation(
                mode,
                entityName,
                operation,
                snapshot.EffectiveTenantId,
                currentValue,
                originalValue,
                $"Platform sentinel {operation.ToLowerInvariant()} (TenantId=Guid.Empty) blocked for '{entityName}' outside platform scope or audited elevation."
            );
            return;
        }

        // Guard 2: Verify actor owns the original persisted tenant boundary.
        if (snapshot.EffectiveTenantId.HasValue)
        {
            if (
                !originalValue.HasValue
                || !MatchesActorTenant(originalValue.Value, snapshot, allowHomeTenantMatch)
            )
            {
                HandleViolation(
                    mode,
                    entityName,
                    operation,
                    snapshot.EffectiveTenantId,
                    currentValue,
                    originalValue,
                    $"Cross-tenant {operation.ToLowerInvariant()} blocked for '{entityName}': persisted {propertyName} '{originalValue?.ToString() ?? "null"}' does not match actor EffectiveTenantId '{snapshot.EffectiveTenantId}'."
                );
            }

            return;
        }

        if (snapshot.IsPlatformScope)
        {
            if (originalValue.HasValue && originalValue.Value != Guid.Empty)
            {
                HandleViolation(
                    mode,
                    entityName,
                    operation,
                    snapshot.EffectiveTenantId,
                    currentValue,
                    originalValue,
                    $"Platform-scoped actor without tenant drill-down cannot {operation.ToLowerInvariant()} '{entityName}' owned by {propertyName} '{originalValue}'."
                );
            }

            return;
        }

        HandleViolation(
            mode,
            entityName,
            operation,
            snapshot.EffectiveTenantId,
            currentValue,
            originalValue,
            $"Unauthenticated or unscoped {operation.ToLowerInvariant()} blocked for '{entityName}' with {propertyName} '{originalValue?.ToString() ?? "null"}'."
        );
    }

    private static bool MatchesActorTenant(
        Guid entityTenantId,
        RlsSessionContextSnapshot snapshot,
        bool allowHomeTenantMatch
    )
    {
        if (snapshot.EffectiveTenantId.HasValue && entityTenantId == snapshot.EffectiveTenantId.Value)
        {
            return true;
        }

        if (
            allowHomeTenantMatch
            && snapshot.HomeTenantId.HasValue
            && entityTenantId == snapshot.HomeTenantId.Value
        )
        {
            return true;
        }

        return false;
    }

    private void HandleViolation(
        RlsEnforcementMode mode,
        string entityName,
        string operation,
        Guid? actorTenantId,
        Guid? entityTenantId,
        Guid? originalEntityTenantId,
        string message
    )
    {
        if (mode == RlsEnforcementMode.Audit)
        {
            _logger.LogWarning(
                "RLS AUDIT VIOLATION (write not blocked in Audit mode): Entity={EntityName}, Operation={Operation}, ActorTenantId={ActorTenantId}, EntityTenantId={EntityTenantId}, OriginalEntityTenantId={OriginalEntityTenantId}. {Message}",
                entityName,
                operation,
                actorTenantId,
                entityTenantId,
                originalEntityTenantId,
                message
            );
            return;
        }

        _logger.LogError(
            "RLS ENFORCE VIOLATION (write blocked): Entity={EntityName}, Operation={Operation}, ActorTenantId={ActorTenantId}, EntityTenantId={EntityTenantId}, OriginalEntityTenantId={OriginalEntityTenantId}. {Message}",
            entityName,
            operation,
            actorTenantId,
            entityTenantId,
            originalEntityTenantId,
            message
        );

        throw new TenantIsolationViolationException(
            message,
            entityName,
            operation,
            actorTenantId,
            entityTenantId,
            originalEntityTenantId
        );
    }

    private static bool IsPlatformSentinelInfrastructureEntity(object entity) =>
        entity is ModuleIdempotencyReceipt or CoreSequenceCounter;

    private static Guid? ReadGuidValue(object? raw) =>
        raw switch
        {
            Guid g => g,
            null => null,
            _ => null,
        };
}
