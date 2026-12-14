using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.DataExchange;
using DataTransfer.Application.DTOs;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Effective entity descriptor, permission/feature evaluation, and related multi-sheet lookup
/// for <see cref="DataExchangeOrchestrator"/> without performing write mutations on GET.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    /// <summary>
    /// Gets the effective column descriptor, custom fields, field-level security restrictions,
    /// and read-only quota snapshot for the requested entity.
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

        var featureCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        await ResolveFeatureFlagsBatchAsync(
            tenantId,
            ["DataTransfer.Access", "DataTransfer.Import", "DataTransfer.Export"],
            featureCache,
            ct
        );

        if (!featureCache.GetValueOrDefault("DataTransfer.Access"))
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

        await ResolveFeatureFlagsBatchAsync(
            tenantId,
            [effectiveDesc.ModuleImportFeatureKey, effectiveDesc.RequiredFeatureKey],
            featureCache,
            ct
        );

        var importStudioEnabled = featureCache.GetValueOrDefault("DataTransfer.Import");
        var exportStudioEnabled = featureCache.GetValueOrDefault("DataTransfer.Export");

        var importFeature =
            importStudioEnabled
            && (
                string.IsNullOrWhiteSpace(effectiveDesc.ModuleImportFeatureKey)
                || featureCache.GetValueOrDefault(effectiveDesc.ModuleImportFeatureKey.Trim())
            )
            && (
                string.IsNullOrWhiteSpace(effectiveDesc.RequiredFeatureKey)
                || featureCache.GetValueOrDefault(effectiveDesc.RequiredFeatureKey.Trim())
            );

        var exportFeature =
            exportStudioEnabled
            && (
                string.IsNullOrWhiteSpace(effectiveDesc.RequiredFeatureKey)
                || featureCache.GetValueOrDefault(effectiveDesc.RequiredFeatureKey.Trim())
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

        var preloadedQuotas = !string.IsNullOrWhiteSpace(effectiveDesc.QuotaResourceType)
            ? await _quotaCounter.GetQuotaStatusesByTenantAsync(
                tenantId,
                [effectiveDesc.QuotaResourceType],
                ct
            )
            : null;
        var quota = await GetReadOnlyQuotaSnapshotAsync(
            tenantId,
            effectiveDesc,
            provider,
            preloadedQuotas,
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            ct
        );

        var catalog = await LoadProviderCatalogAsync(
            tenantId,
            importStudioEnabled,
            exportStudioEnabled,
            ct,
            precheckedFeatures: featureCache,
            prebuiltDescriptors: new Dictionary<string, DataExchangeEntityDescriptor>(
                StringComparer.OrdinalIgnoreCase
            )
            {
                [provider.EntityKey] = effectiveDesc,
            }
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
