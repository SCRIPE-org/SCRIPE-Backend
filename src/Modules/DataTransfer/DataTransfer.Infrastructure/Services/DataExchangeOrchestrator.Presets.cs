using System.Text.Json;
using Core.Application.Common;
using Core.Application.DataExchange;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Mapping;
using DataTransfer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DataTransfer.Infrastructure.Services;

/// <summary>
/// Saved column-mapping preset management for <see cref="DataExchangeOrchestrator"/>.
/// </summary>
public sealed partial class DataExchangeOrchestrator
{
    /// <summary>
    /// Lists saved column-mapping presets for the current tenant, optionally filtered by entity and search query.
    /// </summary>
    /// <param name="entityKey">Optional entity key filter.</param>
    /// <param name="search">Optional case-insensitive name/entity/mode search filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Matching mapping presets ordered with defaults first.</returns>
    public async Task<Result<IReadOnlyList<DataExchangeSavedPresetDto>>> ListPresetsAsync(
        string? entityKey,
        string? search = null,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<IReadOnlyList<DataExchangeSavedPresetDto>>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        if (!HasPerm("datatransfer.presets.view"))
            return Result.Failure<IReadOnlyList<DataExchangeSavedPresetDto>>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Missing permission datatransfer.presets.view."
                )
            );

        var query = _db
            .MappingPresets.AsNoTracking()
            .Where(p => !p.IsDeleted && p.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(entityKey))
        {
            var canonicalKey = TryResolveProvider(entityKey, out var prov)
                ? prov.EntityKey
                : entityKey.Trim();
            query = query.Where(p => p.EntityKey == canonicalKey);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{EscapeLikePattern(search.Trim())}%";
            query = query.Where(p =>
                EF.Functions.Like(p.Name, pattern)
                || EF.Functions.Like(p.EntityKey, pattern)
                || EF.Functions.Like(p.ImportMode, pattern)
            );
        }

        var rows = await query
            .OrderByDescending(p => p.IsDefault)
            .ThenBy(p => p.Name)
            .ToListAsync(ct);
        var dtos = rows.Select(MapPreset).ToList();
        return Result.Success<IReadOnlyList<DataExchangeSavedPresetDto>>(dtos);
    }

    /// <summary>
    /// Creates or updates a saved column-mapping preset for the current tenant.
    /// </summary>
    /// <param name="request">Preset creation or update request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Saved preset DTO or validation/not-found/forbidden failure result.</returns>
    public async Task<Result<DataExchangeSavedPresetDto>> SavePresetAsync(
        SaveMappingPresetRequestDto request,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeSavedPresetDto>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        if (!HasPerm("datatransfer.presets.manage"))
            return Result.Failure<DataExchangeSavedPresetDto>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Missing permission datatransfer.presets.manage."
                )
            );

        if (string.IsNullOrWhiteSpace(request.Name))
            return Result.Failure<DataExchangeSavedPresetDto>(
                Error.Validation("DataTransfer.PresetNameRequired", "Preset name is required.")
            );

        if (!Enum.IsDefined(request.ImportMode))
            return Result.Failure<DataExchangeSavedPresetDto>(
                Error.Validation("DataTransfer.InvalidImportMode", "Invalid import mode.")
            );

        var resolved = TryResolveProvider(request.EntityKey, out var resolvedProvider);
        if (!resolved && _providers.Count > 0)
        {
            return Result.Failure<DataExchangeSavedPresetDto>(
                Error.NotFound(
                    "DataTransfer.UnknownEntity",
                    $"Unknown Data Exchange entity '{request.EntityKey}'."
                )
            );
        }

        var canonicalEntityKey = resolved ? resolvedProvider.EntityKey : request.EntityKey.Trim();

        foreach (var mapping in request.Mappings)
        {
            if (DataExchangeSecurityPolicy.IsHardDeniedField(mapping.TargetFieldKey))
            {
                return Result.Failure<DataExchangeSavedPresetDto>(
                    Error.Forbidden(
                        "DataTransfer.Forbidden",
                        $"Field '{mapping.TargetFieldKey}' is blocked by security policy."
                    )
                );
            }
        }

        if (resolved)
        {
            var (effectiveDesc, flsRestricted) = await BuildEffectiveDescriptorAsync(
                tenantId,
                resolvedProvider,
                ct
            );
            if (
                !string.IsNullOrWhiteSpace(effectiveDesc.RequiredFeatureKey)
                && !await IsFeatureEnabledAsync(tenantId, effectiveDesc.RequiredFeatureKey, ct)
            )
            {
                return Result.Failure<DataExchangeSavedPresetDto>(
                    Error.Forbidden(
                        "FeatureDisabled",
                        $"Feature '{effectiveDesc.RequiredFeatureKey}' is not enabled for this tenant."
                    )
                );
            }

            if (
                !string.IsNullOrWhiteSpace(effectiveDesc.ModuleImportFeatureKey)
                && !await IsFeatureEnabledAsync(tenantId, effectiveDesc.ModuleImportFeatureKey, ct)
            )
            {
                return Result.Failure<DataExchangeSavedPresetDto>(
                    Error.Forbidden(
                        "FeatureDisabled",
                        $"Bulk import feature '{effectiveDesc.ModuleImportFeatureKey}' is not enabled for this tenant."
                    )
                );
            }

            if (!HasPerm(effectiveDesc.RequiredImportPermission))
            {
                return Result.Failure<DataExchangeSavedPresetDto>(
                    Error.Forbidden(
                        "DataTransfer.Forbidden",
                        $"Missing required import permission '{effectiveDesc.RequiredImportPermission}'."
                    )
                );
            }

            var allowedTargetKeys = effectiveDesc
                .Columns.Where(c =>
                    c.IsMappable
                    && !c.IsAutoGenerated
                    && c.Direction
                        is DataExchangeFieldDirection.Both
                            or DataExchangeFieldDirection.ImportOnly
                )
                .Select(c => c.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var mapping in request.Mappings)
            {
                if (flsRestricted.Contains(mapping.TargetFieldKey))
                {
                    return Result.Failure<DataExchangeSavedPresetDto>(
                        Error.Forbidden(
                            "DataTransfer.Forbidden",
                            $"Field '{mapping.TargetFieldKey}' is restricted by field-level security."
                        )
                    );
                }

                if (
                    !string.Equals(
                        mapping.TargetFieldKey,
                        "ExternalKey",
                        StringComparison.OrdinalIgnoreCase
                    ) && !allowedTargetKeys.Contains(mapping.TargetFieldKey)
                )
                {
                    return Result.Failure<DataExchangeSavedPresetDto>(
                        Error.Validation(
                            "DataTransfer.InvalidFieldMapping",
                            $"Field '{mapping.TargetFieldKey}' is not a valid importable column for '{canonicalEntityKey}'."
                        )
                    );
                }
            }
        }

        SavedMappingPreset? entity = null;
        var isCreate = !request.Id.HasValue;
        if (request.Id.HasValue)
        {
            entity = await _db.MappingPresets.FirstOrDefaultAsync(
                p => p.Id == request.Id.Value && !p.IsDeleted && p.TenantId == tenantId,
                ct
            );
            if (entity is null)
                return Result.Failure<DataExchangeSavedPresetDto>(
                    Error.NotFound("DataTransfer.PresetNotFound", "Mapping preset not found.")
                );

            entity.ModifiedAt = DateTime.UtcNow;
            entity.ModifiedBy = _currentUser.Id;
            entity.RowVersion = Guid.NewGuid().ToByteArray();
        }
        else
        {
            entity = new SavedMappingPreset
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityKey = canonicalEntityKey,
            };
            _db.MappingPresets.Add(entity);
        }

        entity.Name = request.Name.Trim();
        entity.ImportMode = request.ImportMode.ToString();
        entity.MappingJson = JsonSerializer.Serialize(request.Mappings, JsonOpts);
        entity.IsDefault = request.IsDefault;

        if (request.IsDefault)
            await ClearSiblingDefaultPresetsAsync(tenantId, entity.EntityKey, entity.Id, ct);

        await _db.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            "DATA_EXCHANGE_PRESET_SAVED",
            JsonSerializer.Serialize(
                new
                {
                    TenantId = tenantId,
                    PresetId = entity.Id,
                    EntityKey = entity.EntityKey,
                    Name = entity.Name,
                    IsDefault = entity.IsDefault,
                    IsCreate = isCreate,
                }
            ),
            ct
        );

        return Result.Success(MapPreset(entity));
    }

    /// <summary>
    /// Marks the specified preset as the default preset for its entity and clears sibling defaults.
    /// </summary>
    /// <param name="presetId">Target preset identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated preset DTO or failure result.</returns>
    public async Task<Result<DataExchangeSavedPresetDto>> SetDefaultPresetAsync(
        Guid presetId,
        CancellationToken ct = default
    )
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure<DataExchangeSavedPresetDto>(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        if (!HasPerm("datatransfer.presets.manage"))
            return Result.Failure<DataExchangeSavedPresetDto>(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Missing permission datatransfer.presets.manage."
                )
            );

        var preset = await _db.MappingPresets.FirstOrDefaultAsync(
            p => p.Id == presetId && !p.IsDeleted && p.TenantId == tenantId,
            ct
        );
        if (preset is null)
            return Result.Failure<DataExchangeSavedPresetDto>(
                Error.NotFound("DataTransfer.PresetNotFound", "Mapping preset not found.")
            );

        await ClearSiblingDefaultPresetsAsync(tenantId, preset.EntityKey, preset.Id, ct);

        preset.IsDefault = true;
        preset.ModifiedAt = DateTime.UtcNow;
        preset.ModifiedBy = _currentUser.Id;
        preset.RowVersion = Guid.NewGuid().ToByteArray();

        await _db.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            "DATA_EXCHANGE_PRESET_DEFAULT_SET",
            JsonSerializer.Serialize(
                new
                {
                    TenantId = tenantId,
                    PresetId = preset.Id,
                    EntityKey = preset.EntityKey,
                    Name = preset.Name,
                }
            ),
            ct
        );

        return Result.Success(MapPreset(preset));
    }

    /// <summary>
    /// Soft-deletes a saved mapping preset owned by the current tenant.
    /// </summary>
    /// <param name="presetId">Preset identifier to soft-delete.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success or not-found/forbidden failure result.</returns>
    public async Task<Result> DeletePresetAsync(Guid presetId, CancellationToken ct = default)
    {
        var tenantId = ResolveTenantIdOrEmpty();
        if (tenantId == Guid.Empty)
            return Result.Failure(
                Error.Validation("DataTransfer.TenantRequired", "Select a tenant context first.")
            );

        if (!HasPerm("datatransfer.presets.manage"))
            return Result.Failure(
                Error.Forbidden(
                    "DataTransfer.Forbidden",
                    "Missing permission datatransfer.presets.manage."
                )
            );

        var preset = await _db.MappingPresets.FirstOrDefaultAsync(
            p => p.Id == presetId && !p.IsDeleted && p.TenantId == tenantId,
            ct
        );
        if (preset is null)
            return Result.Failure(
                Error.NotFound("DataTransfer.PresetNotFound", "Mapping preset not found.")
            );

        preset.IsDeleted = true;
        preset.DeletedAt = DateTime.UtcNow;
        preset.DeletedBy = _currentUser.Id;
        preset.RowVersion = Guid.NewGuid().ToByteArray();
        await _db.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            "DATA_EXCHANGE_PRESET_DELETED",
            JsonSerializer.Serialize(
                new
                {
                    TenantId = tenantId,
                    PresetId = preset.Id,
                    EntityKey = preset.EntityKey,
                    Name = preset.Name,
                }
            ),
            ct
        );

        return Result.Success();
    }

    private async Task ClearSiblingDefaultPresetsAsync(
        Guid tenantId,
        string entityKey,
        Guid keepPresetId,
        CancellationToken ct
    )
    {
        var now = DateTime.UtcNow;
        var others = await _db
            .MappingPresets.Where(p =>
                !p.IsDeleted
                && p.TenantId == tenantId
                && p.EntityKey == entityKey
                && p.Id != keepPresetId
                && p.IsDefault
            )
            .ToListAsync(ct);

        foreach (var other in others)
        {
            other.IsDefault = false;
            other.ModifiedAt = now;
            other.ModifiedBy = _currentUser.Id;
            other.RowVersion = Guid.NewGuid().ToByteArray();
        }
    }

    private DataExchangeSavedPresetDto MapPreset(SavedMappingPreset entity)
    {
        var mappings = string.IsNullOrWhiteSpace(entity.MappingJson)
            ? []
            : JsonSerializer.Deserialize<List<DataExchangeColumnMapping>>(
                entity.MappingJson,
                JsonOpts
            ) ?? [];
        var mode = Enum.TryParse<DataExchangeImportMode>(entity.ImportMode, true, out var m)
            ? m
            : DataExchangeImportMode.Upsert;

        return entity.ToPresetDto(mappings, mode);
    }
}
