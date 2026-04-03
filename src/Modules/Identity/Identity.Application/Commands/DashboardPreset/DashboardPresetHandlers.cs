using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using System.Text.RegularExpressions;


namespace Identity.Application.Commands.DashboardPreset;

// ═══════════════════════════════════════════════════════════
// GET DASHBOARD PRESETS (list all visible to tenant)
// ═══════════════════════════════════════════════════════════

public sealed record GetDashboardPresetsQuery() : IQuery<List<DashboardPresetListResponse>>;

public sealed class GetDashboardPresetsQueryHandler
    : IQueryHandler<GetDashboardPresetsQuery, List<DashboardPresetListResponse>>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public GetDashboardPresetsQueryHandler(
        ICustomizationRepository customizationRepo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser)
    {
        _customizationRepo = customizationRepo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<List<DashboardPresetListResponse>>> Handle(
        GetDashboardPresetsQuery request, CancellationToken ct)
    {
        var presets = await _customizationRepo.GetDashboardPresetsAsync(
            _currentUser.TenantId, ct);

        var result = presets.Select(p => new DashboardPresetListResponse
        {
            Id = _idEncryption.Encrypt(p.Id),
            Name = p.Name,
            Slug = p.Slug,
            Description = p.Description,
            Category = p.Category,
            AccentColor = p.AccentColor,
            PreviewImageUrl = p.PreviewImageUrl,
            IsSystem = p.IsSystem,
            DisplayOrder = p.DisplayOrder,
            TagsJson = p.TagsJson,
            CreatedAt = p.CreatedAt,
        }).ToList();

        return result;
    }
}

// ═══════════════════════════════════════════════════════════
// SAVE CURRENT DASHBOARD AS PRESET
// ═══════════════════════════════════════════════════════════

public sealed class SaveDashboardPresetCommandHandler
    : ICommandHandler<SaveDashboardPresetCommand, string>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public SaveDashboardPresetCommandHandler(
        ICustomizationRepository customizationRepo,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _customizationRepo = customizationRepo;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(SaveDashboardPresetCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;

        // Get the current tenant's DashboardThemeJson to snapshot
        string? themeDataJson = null;

        if (tenantId.HasValue)
        {
            var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
            if (tenant?.Settings == null)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

            themeDataJson = tenant.Settings.DashboardThemeJson;
        }
        else
        {
            // System admin — snapshot system-level dashboard theme
            var sys = await _customizationRepo.GetSystemSettingsAsync(ct);
            themeDataJson = sys?.DashboardThemeJson;
        }

        if (string.IsNullOrEmpty(themeDataJson))
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["dashboardPreset.noThemeToSave"] ?? "No dashboard theme configured to save as a preset.");

        // Generate slug from name
        var slug = GenerateSlug(request.Name);

        var preset = new Identity.Domain.Entities.DashboardPreset
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Slug = slug,
            Description = request.Description,
            Category = request.Category,
            AccentColor = request.AccentColor,
            TagsJson = request.TagsJson,
            ThemeDataJson = themeDataJson,
            IsSystem = false,
            TenantId = tenantId,
            CreatedByAdminId = _currentUser.Id!.Value,
            IsActive = true,
        };

        await _customizationRepo.AddDashboardPresetAsync(preset, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(preset.Id);
    }

    private static string GenerateSlug(string name)
    {
        var slug = name.ToLowerInvariant();
        slug = Regex.Replace(slug, @"[^a-z0-9\s-]", "");
        slug = Regex.Replace(slug, @"\s+", "-");
        slug = Regex.Replace(slug, @"-+", "-").Trim('-');
        // Add timestamp suffix for uniqueness
        return $"{slug}-{DateTime.UtcNow:yyyyMMddHHmmss}";
    }
}

// ═══════════════════════════════════════════════════════════
// APPLY DASHBOARD PRESET TO CURRENT TENANT
// ═══════════════════════════════════════════════════════════

public sealed class ApplyDashboardPresetCommandHandler
    : ICommandHandler<ApplyDashboardPresetCommand>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public ApplyDashboardPresetCommandHandler(
        ICustomizationRepository customizationRepo,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _customizationRepo = customizationRepo;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(ApplyDashboardPresetCommand request, CancellationToken ct)
    {
        var presetId = _idEncryption.Decrypt(request.PresetId);
        if (presetId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("preset") }]);

        var preset = await _customizationRepo.GetDashboardPresetByIdAsync(presetId, ct);
        if (preset == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("preset"));

        if (string.IsNullOrEmpty(preset.ThemeDataJson))
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["dashboardPreset.emptyTheme"] ?? "This preset has no theme data to apply.");

        var tenantId = _currentUser.TenantId;

        if (tenantId.HasValue)
        {
            // Verify the preset is visible to this tenant
            if (!preset.IsSystem && preset.TenantId != tenantId)
                return Error.Forbidden(ErrorCodes.Forbidden,
                    _l["dashboardPreset.notVisible"] ?? "This preset is not available to your tenant.");

            var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
            if (tenant?.Settings == null)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

            // Copy-on-apply: snapshot the preset's theme data into tenant settings
            tenant.Settings.DashboardThemeJson = preset.ThemeDataJson;
            _tenantRepository.Update(tenant);
        }
        else
        {
            // System admin — apply to system-level defaults
            var sys = await _customizationRepo.GetSystemSettingsAsync(ct)
                      ?? new SystemSettings { Id = Guid.NewGuid() };
            sys.DashboardThemeJson = preset.ThemeDataJson;
            await _customizationRepo.UpsertSystemSettingsAsync(sys, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════
// DELETE DASHBOARD PRESET (tenant-owned only)
// ═══════════════════════════════════════════════════════════

public sealed class DeleteDashboardPresetCommandHandler
    : ICommandHandler<DeleteDashboardPresetCommand>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public DeleteDashboardPresetCommandHandler(
        ICustomizationRepository customizationRepo,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _customizationRepo = customizationRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteDashboardPresetCommand request, CancellationToken ct)
    {
        var presetId = _idEncryption.Decrypt(request.PresetId);
        if (presetId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("preset") }]);

        var preset = await _customizationRepo.GetDashboardPresetByIdAsync(presetId, ct);
        if (preset == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("preset"));

        // Cannot delete system presets
        if (preset.IsSystem)
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["dashboardPreset.cannotDeleteSystem"] ?? "System presets cannot be deleted.");

        // Only the owning tenant can delete
        var tenantId = _currentUser.TenantId;
        if (preset.TenantId != tenantId)
            return Error.Forbidden(ErrorCodes.Forbidden,
                _l["dashboardPreset.notOwner"] ?? "You can only delete presets you own.");

        _customizationRepo.DeleteDashboardPreset(preset);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
