using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Entity catalog discovery, effective descriptor resolution, and multi-sheet DAG relationship detection
/// for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    /// <summary>
    /// Lists all registered Data Exchange entities accessible to the current tenant caller,
    /// including permission flags, remaining quota snapshots, and related multi-sheet entity keys.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Sorted entity summary descriptors, or a validation/feature failure result.</returns>
    public async Task<Result<IReadOnlyList<DataExchangeEntitySummaryDto>>> ListEntitiesAsync(
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<DataExchangeEntitySummaryDto>>(
                Error.Validation(
                    "DataTransfer.TenantRequired",
                    "Select a tenant context before opening Data Exchange Studio."
                )
            );
        }

        if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct))
        {
            return Result.Failure<IReadOnlyList<DataExchangeEntitySummaryDto>>(
                Error.Forbidden(
                    "FeatureDisabled",
                    "Data Exchange Studio is not enabled for this edition."
                )
            );
        }

        var importStudioEnabled = await IsFeatureEnabledAsync(tenantId, "DataTransfer.Import", ct);
        var exportStudioEnabled = await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", ct);

        var catalog = await LoadProviderCatalogAsync(
            tenantId,
            importStudioEnabled,
            exportStudioEnabled,
            ct
        );
        var descriptorsByKey = catalog.ToDictionary(
            e => e.Descriptor.EntityKey,
            e => e.Descriptor,
            StringComparer.OrdinalIgnoreCase
        );
        var accessibleKeys = catalog
            .Where(e => e.CanImport || e.CanExport)
            .Select(e => e.Descriptor.EntityKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var items = new List<DataExchangeEntitySummaryDto>();
        foreach (var entry in catalog)
        {
            if (!entry.CanImport && !entry.CanExport)
                continue;

            var desc = entry.Descriptor;
            var quota = await GetEffectiveQuotaSnapshotAsync(tenantId, desc, entry.Provider, ct);
            var relatedMultiSheetKeys = ComputeRelatedMultiSheetEntityKeys(
                desc.EntityKey,
                descriptorsByKey,
                accessibleKeys
            );

            items.Add(
                new DataExchangeEntitySummaryDto(
                    EntityKey: desc.EntityKey,
                    OwningModule: desc.OwningModule,
                    DisplayNameEn: desc.DisplayNameEn,
                    DisplayNameAr: desc.DisplayNameAr,
                    DescriptionEn: desc.DescriptionEn,
                    DescriptionAr: desc.DescriptionAr,
                    SupportsBulkAutoCreateLookup: desc.SupportsBulkAutoCreateLookup,
                    SupportsIdentityOnboardingModes: desc.SupportsIdentityOnboardingModes,
                    SupportedModes: desc.SupportedModes,
                    ParentEntityKeys: desc.ParentEntityKeys,
                    RemainingQuotaSlots: quota.IsEnforced ? quota.RemainingSlots : null,
                    QuotaMaxLimit: quota.IsEnforced ? quota.MaxLimit : null,
                    IsImportFeatureEnabled: entry.IsImportFeatureEnabled,
                    IsExportFeatureEnabled: entry.IsExportFeatureEnabled,
                    CanImport: entry.CanImport,
                    CanExport: entry.CanExport,
                    RelatedMultiSheetEntityKeys: relatedMultiSheetKeys
                )
            );
        }

        var sortedItems = items
            .OrderBy(i => i.OwningModule, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.DisplayNameEn, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result.Success<IReadOnlyList<DataExchangeEntitySummaryDto>>(sortedItems);
    }

    /// <summary>
    /// Gets the effective column descriptor, custom fields, field-level security restrictions,
    /// and quota snapshot for the requested entity.
    /// </summary>
    /// <param name="entityKey">Target Data Exchange entity key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The effective descriptor response, or a not-found/forbidden failure result.</returns>
    public async Task<Result<DataExchangeDescriptorResponseDto>> GetEntityDescriptorAsync(
        string entityKey,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
        {
            return Result.Failure<DataExchangeDescriptorResponseDto>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );
        }

        var providerResult = ResolveProviderResult(entityKey);
        if (providerResult.IsFailure)
            return Result.Failure<DataExchangeDescriptorResponseDto>(providerResult.Error);

        if (!await IsFeatureEnabledAsync(tenantId, "DataTransfer.Access", ct))
        {
            return Result.Failure<DataExchangeDescriptorResponseDto>(
                Error.Forbidden(
                    "FeatureDisabled",
                    "Data Exchange Studio is not enabled for this edition."
                )
            );
        }

        var provider = providerResult.Value;
        var (effectiveDesc, restricted) = await BuildEffectiveDescriptorAsync(
            tenantId,
            provider,
            ct
        );
        var quota = await GetEffectiveQuotaSnapshotAsync(tenantId, effectiveDesc, provider, ct);

        var importStudioEnabled = await IsFeatureEnabledAsync(tenantId, "DataTransfer.Import", ct);
        var exportStudioEnabled = await IsFeatureEnabledAsync(tenantId, "DataTransfer.Export", ct);

        var importFeature =
            importStudioEnabled
            && (
                string.IsNullOrWhiteSpace(effectiveDesc.ModuleImportFeatureKey)
                || await IsFeatureEnabledAsync(tenantId, effectiveDesc.ModuleImportFeatureKey, ct)
            )
            && (
                string.IsNullOrWhiteSpace(effectiveDesc.RequiredFeatureKey)
                || await IsFeatureEnabledAsync(tenantId, effectiveDesc.RequiredFeatureKey, ct)
            );

        var exportFeature =
            exportStudioEnabled
            && (
                string.IsNullOrWhiteSpace(effectiveDesc.RequiredFeatureKey)
                || await IsFeatureEnabledAsync(tenantId, effectiveDesc.RequiredFeatureKey, ct)
            );

        var canImport =
            importFeature
            && HasPerm(effectiveDesc.RequiredImportPermission)
            && (
                HasPerm(effectiveDesc.RequiredCreatePermission)
                || HasPerm(effectiveDesc.RequiredUpdatePermission)
            );
        var canExport =
            exportFeature
            && HasPerm(effectiveDesc.RequiredExportPermission)
            && HasPerm(effectiveDesc.RequiredViewPermission);

        if (!canImport && !canExport)
        {
            return Result.Failure<DataExchangeDescriptorResponseDto>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "You do not hold required import or export permissions for this entity."
                )
            );
        }

        var catalog = await LoadProviderCatalogAsync(
            tenantId,
            importStudioEnabled,
            exportStudioEnabled,
            ct
        );
        var descriptorsByKey = catalog.ToDictionary(
            e => e.Descriptor.EntityKey,
            e => e.Descriptor,
            StringComparer.OrdinalIgnoreCase
        );
        descriptorsByKey[effectiveDesc.EntityKey] = effectiveDesc;

        var accessibleKeys = catalog
            .Where(e => e.CanImport || e.CanExport)
            .Select(e => e.Descriptor.EntityKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        accessibleKeys.Add(effectiveDesc.EntityKey);

        var relatedMultiSheetKeys = ComputeRelatedMultiSheetEntityKeys(
            effectiveDesc.EntityKey,
            descriptorsByKey,
            accessibleKeys
        );
        var schemaFingerprint = SpreadsheetStreamEngine.ComputeSchemaFingerprint(
            effectiveDesc.Columns
        );

        return Result.Success(
            new DataExchangeDescriptorResponseDto(
                Descriptor: effectiveDesc,
                QuotaUsed: quota.Used,
                QuotaReserved: quota.Reserved,
                QuotaMaxLimit: quota.IsEnforced ? quota.MaxLimit : null,
                QuotaRemainingSlots: quota.IsEnforced ? quota.RemainingSlots : null,
                IsQuotaEnforced: quota.IsEnforced,
                IsImportFeatureEnabled: importFeature,
                IsExportFeatureEnabled: exportFeature,
                CanImport: canImport,
                CanExport: canExport,
                RestrictedFieldKeys: restricted,
                RelatedMultiSheetEntityKeys: relatedMultiSheetKeys,
                SchemaFingerprint: schemaFingerprint
            )
        );
    }
}
