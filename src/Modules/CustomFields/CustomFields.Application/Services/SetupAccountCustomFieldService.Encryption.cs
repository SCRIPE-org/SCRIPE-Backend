using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Services;

/// <summary>
/// Represents the SetupAccountCustomFieldService type.
/// </summary>
public sealed partial class SetupAccountCustomFieldService
{
    private readonly ITenantEncryptionKeyRepository? _tenantKeys;

    private async Task<(
        string TenantCode,
        int? TenantVersion,
        string? TenantSecret
    )> ResolveTenantEncryptionContextAsync(Guid? tenantId, CancellationToken ct)
    {
        var targetTenantId = tenantId ?? Guid.Empty;
        var tenantCode = "default";
        string? tenantSecret = null;
        int? tenantVersion = null;

        if (_fieldEncryption != null && _tenantKeys != null && targetTenantId != Guid.Empty)
        {
            var tKey = await _tenantKeys.GetByTenantIdAsync(targetTenantId, ct);
            if (
                tKey != null
                && tKey.Status == CustomFields.Domain.Enums.EncryptionKeyStatus.Active
                && !string.IsNullOrEmpty(tKey.EncryptedTenantSecret)
            )
            {
                tenantCode = tKey.TenantCode;
                tenantVersion = tKey.ActiveVersion;
                tenantSecret = _fieldEncryption.DecryptTenantSecret(tKey.EncryptedTenantSecret);
            }
        }

        return (tenantCode, tenantVersion, tenantSecret);
    }
}
