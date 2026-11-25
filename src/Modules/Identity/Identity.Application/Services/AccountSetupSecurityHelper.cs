using System.Security.Cryptography;
using System.Text;

namespace Identity.Application.Services;

/// <summary>
/// Security and masking helper utilities for account setup tokens and email addresses.
/// </summary>
public static class AccountSetupSecurityHelper
{
    /// <summary>
    /// Masks an email address for safe display in notification messages and audit responses.
    /// </summary>
    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        {
            return "your registered email";
        }

        var parts = email.Split('@');
        var name = parts[0];
        var domain = parts[1];

        if (name.Length <= 2)
        {
            return $"{name[0]}*@{domain}";
        }

        return $"{name[0]}{new string('*', Math.Min(name.Length - 2, 4))}{name[^1]}@{domain}";
    }

    /// <summary>
    /// Generates a cryptographically secure, URL-safe 32-byte token.
    /// </summary>
    public static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    /// <summary>
    /// Computes the SHA256 base64 hash of a setup token for secure storage.
    /// </summary>
    public static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }

    /// <summary>
    /// Returns <c>true</c> when the admin belongs to a tenant that is suspended, deactivated, or deleted,
    /// so public setup endpoints never expose onboarding metadata for unavailable workspaces.
    /// </summary>
    public static async Task<bool> IsTenantUnavailableAsync(
        Identity.Domain.Entities.Admin admin,
        Identity.Domain.Interfaces.ITenantRepository? tenantRepository,
        CancellationToken ct
    )
    {
        if (!admin.TenantId.HasValue)
        {
            return false;
        }

        if (admin.Tenant is not null)
        {
            return admin.Tenant.IsSuspended || !admin.Tenant.IsActive || admin.Tenant.IsDeleted;
        }

        if (tenantRepository is not null)
        {
            return !await tenantRepository.IsActiveTenantAsync(admin.TenantId.Value, ct);
        }

        return false;
    }
}
