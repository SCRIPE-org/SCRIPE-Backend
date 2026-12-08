using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.Exceptions;
using Core.Domain.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Evaluates write-side tenant-discriminator invariants (<c>TenantId</c>, <c>ScopedTenantId</c>,
/// <c>MemberTenantId</c>) on added, modified, and deleted EF Core change-tracker entries.
/// </summary>
internal static class RlsTenantWritePolicyValidator
{
    public static void ValidateDiscriminatorProperty(
        EntityEntry entry,
        string propName,
        RlsEntityPolicySpec? spec,
        RlsSessionContextSnapshot snapshot,
        RlsEnforcementMode mode,
        ILogger logger
    )
    {
        var tenantIdProperty = entry.Metadata.FindProperty(propName);
        if (tenantIdProperty is null)
            return;

        var clrType = tenantIdProperty.ClrType;
        if (clrType != typeof(Guid) && clrType != typeof(Guid?))
            return;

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
                mode,
                logger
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
                mode,
                logger
            );
        }
    }

    public static void HandleViolation(
        ILogger logger,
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
            logger.LogWarning(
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

        logger.LogError(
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

    private static void ValidateAddedEntry(
        EntityEntry entry,
        string propertyName,
        bool isNullable,
        bool isPlatformSentinelEntity,
        bool allowHomeTenantMatch,
        RlsSessionContextSnapshot snapshot,
        RlsEnforcementMode mode,
        ILogger logger
    )
    {
        var entityName = entry.Metadata.ClrType.Name;
        var propertyEntry = entry.Property(propertyName);
        var currentValue = ReadGuidValue(propertyEntry.CurrentValue);

        if (isPlatformSentinelEntity && currentValue == Guid.Empty)
        {
            if (snapshot.IsPlatformScope || snapshot.IsBypassActive)
                return;

            HandleViolation(
                logger,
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
                    logger,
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
                    logger,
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

        if (snapshot.EffectiveTenantId.HasValue)
        {
            if (
                !currentValue.HasValue
                || currentValue.Value == Guid.Empty
                || !MatchesActorTenant(currentValue.Value, snapshot, allowHomeTenantMatch)
            )
            {
                HandleViolation(
                    logger,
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
                    logger,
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
            logger,
            mode,
            entityName,
            "Insert",
            snapshot.EffectiveTenantId,
            currentValue,
            originalEntityTenantId: null,
            $"Unauthenticated or unscoped insert blocked for '{entityName}' with {propertyName} '{currentValue?.ToString() ?? "null"}'."
        );
    }

    private static void ValidateModifiedOrDeletedEntry(
        EntityEntry entry,
        string propertyName,
        bool isPlatformSentinelEntity,
        bool allowHomeTenantMatch,
        RlsSessionContextSnapshot snapshot,
        RlsEnforcementMode mode,
        ILogger logger
    )
    {
        var entityName = entry.Metadata.ClrType.Name;
        var operation = entry.State == EntityState.Deleted ? "Delete" : "Update";
        var propertyEntry = entry.Property(propertyName);
        var originalValue = ReadGuidValue(propertyEntry.OriginalValue);
        var currentValue = ReadGuidValue(propertyEntry.CurrentValue);

        if (originalValue != currentValue)
        {
            HandleViolation(
                logger,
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

        if (isPlatformSentinelEntity && originalValue == Guid.Empty)
        {
            if (snapshot.IsPlatformScope || snapshot.IsBypassActive)
                return;

            HandleViolation(
                logger,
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

        if (snapshot.EffectiveTenantId.HasValue)
        {
            if (
                !originalValue.HasValue
                || !MatchesActorTenant(originalValue.Value, snapshot, allowHomeTenantMatch)
            )
            {
                HandleViolation(
                    logger,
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
                    logger,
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
            logger,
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
    ) =>
        (snapshot.EffectiveTenantId.HasValue && entityTenantId == snapshot.EffectiveTenantId.Value)
        || (
            allowHomeTenantMatch
            && snapshot.HomeTenantId.HasValue
            && entityTenantId == snapshot.HomeTenantId.Value
        );

    private static bool IsPlatformSentinelInfrastructureEntity(object entity) =>
        entity is ModuleIdempotencyReceipt or CoreSequenceCounter;

    private static Guid? ReadGuidValue(object? raw) => raw is Guid g ? g : null;
}
