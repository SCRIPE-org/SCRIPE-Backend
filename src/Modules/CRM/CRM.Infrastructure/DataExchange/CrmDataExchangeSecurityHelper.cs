using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Application.Localization;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.DataExchange;

/// <summary>
/// Shared security enforcement helpers for CRM Data Exchange lookup resolution and bulk import chunks:
/// D4/B record-level visibility, tenant/actor isolation, and role-based Write FLS checks.
/// </summary>
internal static partial class CrmDataExchangeSecurityHelper
{
    public static bool TryValidateImportContext(
        DataExchangeExecutionContext context,
        ICurrentUser? currentUser,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        IRestrictedFieldsResolver? restrictedFieldsResolver,
        out bool enforceVisibility,
        out Guid callerUserId
    )
    {
        if (
            context.TenantId == Guid.Empty
            || currentUser is null
            || !currentUser.IsAuthenticated
            || currentUser.Id is not Guid uid
            || uid == Guid.Empty
            || visibilityPolicy is null
            || restrictedFieldsResolver is null
            || uid != context.ActorUserId
        )
        {
            enforceVisibility = false;
            callerUserId = Guid.Empty;
            return false;
        }

        if (
            currentUser.EffectiveTenantId.HasValue
            && currentUser.EffectiveTenantId.Value != context.TenantId
        )
        {
            enforceVisibility = false;
            callerUserId = Guid.Empty;
            return false;
        }

        if (!currentUser.EffectiveTenantId.HasValue && currentUser.ClaimTenantId.HasValue)
        {
            enforceVisibility = false;
            callerUserId = Guid.Empty;
            return false;
        }

        enforceVisibility = true;
        callerUserId = uid;
        return true;
    }

    public static async Task<bool> IsRecordVisibleAsync<TEntity>(
        TEntity record,
        Guid tenantId,
        Guid callerUserId,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        CrmGrantEntityType grantType,
        Dictionary<CrmGrantEntityType, CrmActiveGrants> grantCache,
        CancellationToken ct
    )
        where TEntity : class, ICrmScopedRecord
    {
        if (!grantCache.TryGetValue(grantType, out var grants))
        {
            grants = await visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId,
                callerUserId,
                DateTime.UtcNow,
                grantType,
                ct
            );
            grantCache[grantType] = grants;
        }

        return visibilityPolicy.IsVisible(
            record,
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            grants
        );
    }

    public static async Task<HashSet<string>?> ResolveExpandedRestrictedFieldsAsync(
        IRestrictedFieldsResolver? resolver,
        ICurrentUser? currentUser,
        string resource,
        (string ColumnKey, string Alias)[] aliases,
        CancellationToken ct
    )
    {
        if (resolver is null || (currentUser?.IsSystemProtectedUser ?? false))
            return null;

        var raw = await resolver.GetRestrictedFieldsAsync(resource, ct);
        if (raw is null || raw.Count == 0)
            return null;

        return CrmExportVisibilityHelper.ExpandRestrictedFields(raw, aliases);
    }

    public static string? FindRestrictedWriteColumn(
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        bool isExistingRecord,
        IReadOnlySet<string>? expandedRestricted,
        IReadOnlyList<(string ColumnKey, bool PreservesBlankOnUpdate, bool IsLookup)> fieldRules
    )
    {
        if (expandedRestricted is null || expandedRestricted.Count == 0)
            return null;

        foreach (var (columnKey, preservesBlankOnUpdate, isLookup) in fieldRules)
        {
            if (!expandedRestricted.Contains(columnKey))
                continue;

            var hasNonNullValue =
                CrmDataExchangeHelpers.GetValue(row.Values, columnKey) is not null;
            var hasLookupValue =
                isLookup
                && row.ResolvedLookups.TryGetValue(columnKey, out var gid)
                && gid != Guid.Empty;
            var clearsExistingViaMask =
                isExistingRecord
                && !preservesBlankOnUpdate
                && CrmDataExchangeHelpers.HasMappedField(context, columnKey)
                && row.Values.ContainsKey(columnKey);

            if (hasNonNullValue || hasLookupValue || clearsExistingViaMask)
                return columnKey;
        }

        return null;
    }

    public static DataExchangeChunkResult CreateChunkForbiddenResult(
        IReadOnlyList<DataExchangeRowPayload> rows
    )
    {
        var outcomes = new List<DataExchangeRowOutcome>(rows.Count);
        foreach (var row in rows)
        {
            outcomes.Add(
                new DataExchangeRowOutcome(
                    row.RowNumber,
                    false,
                    null,
                    false,
                    row.ExternalKey,
                    "CRM_FORBIDDEN",
                    "TenantId",
                    "Caller is not authorized for the target tenant or actor context."
                )
            );
        }

        return new DataExchangeChunkResult(outcomes, 0);
    }

    public static DataExchangeRowOutcome CreateFieldRestrictedOutcome(
        DataExchangeRowPayload row,
        string columnKey,
        string resource
    ) =>
        new(
            row.RowNumber,
            false,
            null,
            false,
            row.ExternalKey,
            ErrorCodes.FieldRestricted,
            columnKey,
            $"Write access denied for restricted fields on {resource}."
        );

    public static DataExchangeRowOutcome CreateVisibilityDeniedOutcome(
        DataExchangeRowPayload row,
        string fieldName,
        string message
    ) =>
        new(
            row.RowNumber,
            false,
            null,
            false,
            row.ExternalKey,
            "ACCESS_DENIED",
            fieldName,
            message
        );

    public static List<DataExchangeRowPayload> FilterEligibleRowsByWriteFls(
        IReadOnlyList<DataExchangeRowPayload> rows,
        DataExchangeExecutionContext context,
        IReadOnlySet<string>? expandedRestricted,
        IReadOnlyList<(string ColumnKey, bool PreservesBlankOnUpdate, bool IsLookup)> fieldRules,
        string resource,
        List<DataExchangeRowOutcome> outcomes
    )
    {
        var eligible = new List<DataExchangeRowPayload>(rows.Count);
        foreach (var row in rows)
        {
            var col = FindRestrictedWriteColumn(
                row,
                context,
                isExistingRecord: context.Mode == DataExchangeImportMode.Update,
                expandedRestricted,
                fieldRules
            );
            if (col is not null)
                outcomes.Add(CreateFieldRestrictedOutcome(row, col, resource));
            else
                eligible.Add(row);
        }
        return eligible;
    }

    public static async Task<DataExchangeRowOutcome?> CheckExistingUpdateAllowedAsync<TEntity>(
        TEntity existing,
        DataExchangeRowPayload row,
        DataExchangeExecutionContext context,
        bool enforceVisibility,
        Guid callerUserId,
        ICrmRecordVisibilityPolicy? visibilityPolicy,
        CrmGrantEntityType grantType,
        Dictionary<CrmGrantEntityType, CrmActiveGrants> grantCache,
        IReadOnlySet<string>? expandedRestricted,
        IReadOnlyList<(string ColumnKey, bool PreservesBlankOnUpdate, bool IsLookup)> fieldRules,
        string resource,
        string visibilityField,
        string visibilityDeniedMessage
    )
        where TEntity : class, ICrmScopedRecord
    {
        if (
            enforceVisibility
            && !await IsRecordVisibleAsync(
                existing,
                context.TenantId,
                callerUserId,
                visibilityPolicy!,
                grantType,
                grantCache,
                context.CancellationToken
            )
        )
        {
            return CreateVisibilityDeniedOutcome(row, visibilityField, visibilityDeniedMessage);
        }

        var flsCol = FindRestrictedWriteColumn(
            row,
            context,
            isExistingRecord: true,
            expandedRestricted,
            fieldRules
        );
        return flsCol is not null ? CreateFieldRestrictedOutcome(row, flsCol, resource) : null;
    }

    public static async Task<Dictionary<Guid, CrmAccountContactRef>> LoadVisibleAccountMapAsync(
        CRMDbContext db,
        Guid tenantId,
        IEnumerable<Guid> accountIds,
        CancellationToken ct
    )
    {
        var map = new Dictionary<Guid, CrmAccountContactRef>();
        foreach (var chunk in accountIds.Where(id => id != Guid.Empty).Distinct().Chunk(200))
        {
            foreach (
                var acc in await db
                    .AccountContactRefs.AsNoTracking()
                    .Where(a => a.TenantId == tenantId && !a.IsDeleted && chunk.Contains(a.Id))
                    .ToListAsync(ct)
            )
                map[acc.Id] = acc;
        }
        return map;
    }
}
