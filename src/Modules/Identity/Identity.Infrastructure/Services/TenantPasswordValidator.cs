using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Validates passwords against tenant-specific security settings.
/// Supports settings inheritance from parent tenant.
/// </summary>
public class TenantPasswordValidator : ITenantPasswordValidator
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ILocalizer _l;

    // Default values when no settings exist
    private const int DefaultMinLength = 8;
    private const bool DefaultRequireUppercase = true;
    private const bool DefaultRequireNumber = true;
    private const bool DefaultRequireSpecial = false;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantPasswordValidator"/>.
    /// </summary>
    public TenantPasswordValidator(ITenantRepository tenantRepository, ILocalizer localizer)
    {
        _tenantRepository = tenantRepository;
        _l = localizer;
    }

    /// <inheritdoc />
    public async Task<Result> ValidateAsync(
        string password,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        // Get settings with inheritance
        var settings = await GetEffectiveSettingsAsync(tenantId, ct);

        var minLength = settings?.PasswordMinLength ?? DefaultMinLength;
        var requireUppercase = settings?.PasswordRequireUppercase ?? DefaultRequireUppercase;
        var requireNumber = settings?.PasswordRequireNumber ?? DefaultRequireNumber;
        var requireSpecial = settings?.PasswordRequireSpecial ?? DefaultRequireSpecial;

        var errors = new List<string>();

        // Validate minimum length
        if (password.Length < minLength)
        {
            errors.Add(_l["password.minLength", new { min = minLength }]);
        }

        // Validate uppercase requirement
        if (requireUppercase && !password.Any(char.IsUpper))
        {
            errors.Add(_l["password.uppercase"]);
        }

        // Validate number requirement
        if (requireNumber && !password.Any(char.IsDigit))
        {
            errors.Add(_l["password.digit"]);
        }

        // Validate special character requirement
        if (requireSpecial && !password.Any(c => !char.IsLetterOrDigit(c)))
        {
            errors.Add(_l["password.special"]);
        }

        if (errors.Count > 0)
        {
            return Error.Validation(string.Join(". ", errors));
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<TenantPasswordPolicyDto> GetPasswordPolicyAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var settings = await GetEffectiveSettingsAsync(tenantId, ct);
        return new TenantPasswordPolicyDto(
            settings?.PasswordMinLength ?? DefaultMinLength,
            settings?.PasswordRequireUppercase ?? DefaultRequireUppercase,
            settings?.PasswordRequireNumber ?? DefaultRequireNumber,
            settings?.PasswordRequireSpecial ?? DefaultRequireSpecial
        );
    }

    /// <inheritdoc />
    public async Task<bool> IsPasswordExpiredAsync(
        DateTime? passwordLastChanged,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        if (!passwordLastChanged.HasValue)
        {
            // Never set = not expired (allow first login)
            return false;
        }

        var settings = await GetEffectiveSettingsAsync(tenantId, ct);
        var expiryDays = settings?.PasswordExpiryDays;

        if (!expiryDays.HasValue || expiryDays.Value <= 0)
        {
            // No expiry configured
            return false;
        }

        var expiryDate = passwordLastChanged.Value.AddDays(expiryDays.Value);
        return DateTime.UtcNow > expiryDate;
    }

    /// <summary>
    /// Gets effective settings for a tenant, with inheritance from parent if not set.
    /// </summary>
    private async Task<TenantSettings?> GetEffectiveSettingsAsync(
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (!tenantId.HasValue)
        {
            // System-level, use defaults
            return null;
        }

        var tenant = await _tenantRepository.GetByIdAsync(
            tenantId.Value,
            ["Settings", "ParentTenant.Settings"],
            ct
        );
        if (tenant == null)
        {
            return null;
        }

        // If this tenant has settings, use them
        if (tenant.Settings != null)
        {
            return tenant.Settings;
        }

        // Otherwise, inherit from parent (recursively up the chain)
        if (tenant.ParentTenantId.HasValue)
        {
            return await GetEffectiveSettingsAsync(tenant.ParentTenantId.Value, ct);
        }

        // No settings found in hierarchy, use defaults
        return null;
    }
}
