using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Identity.Application.Abstractions;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;
using DomainUser = Identity.Domain.Entities.User;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Shared normalization, cryptographic digest, workspace authorization, and policy-merging
/// primitives used across password recovery workflows.
/// </summary>
internal static class PasswordRecoveryHelpers
{
    internal const string PurposeOtpScope = "otp-scope";

    internal static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    internal static string ComputeLowerSha256Hex(string rawToken) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    internal static string GenerateUrlSafeToken(int byteCount = 32)
    {
        var rawBytes = RandomNumberGenerator.GetBytes(byteCount);
        return Convert.ToBase64String(rawBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    internal static bool IsEligibleUser(DomainUser user) =>
        !user.IsDeleted
        && user.IsActive
        && user.IsAccountActivated
        && (
            user.Tenant is null
            || (user.Tenant.IsActive && !user.Tenant.IsSuspended && !user.Tenant.IsDeleted)
        );

    internal static bool IsEligibleCustomerAccount(CustomerAccountEntity customerAccount) =>
        !customerAccount.IsDeleted
        && customerAccount.IsActive
        && customerAccount.IsAccountActivated
        && (
            customerAccount.Tenant is null
            || (
                customerAccount.Tenant.IsActive
                && !customerAccount.Tenant.IsSuspended
                && !customerAccount.Tenant.IsDeleted
            )
        );

    internal static string ResolveMethod(string? explicitMethod, string? code)
    {
        if (!string.IsNullOrWhiteSpace(explicitMethod))
        {
            var normalized = explicitMethod.Trim().ToLowerInvariant();
            if (normalized is "magic_link" or "magic-link" or "magiclink" or "link")
            {
                return Identity.Domain.Entities.PasswordResetToken.PurposeMagicLink;
            }

            if (normalized is "otp" or "code")
            {
                return "otp";
            }

            return normalized;
        }

        return !string.IsNullOrWhiteSpace(code) && code.Length <= 12 && code.All(char.IsDigit)
            ? "otp"
            : Identity.Domain.Entities.PasswordResetToken.PurposeMagicLink;
    }

    internal static string SerializeAllowedTenantIds(IEnumerable<Guid?> tenantIds)
    {
        var values = tenantIds.Select(id => id ?? Guid.Empty).Distinct().ToList();
        return JsonSerializer.Serialize(values);
    }

    internal static HashSet<Guid> DeserializeAllowedTenantIds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            var ids = JsonSerializer.Deserialize<List<Guid>>(json);
            return ids is { Count: > 0 } ? ids.ToHashSet() : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    internal static PasswordPolicyDto MergeStrictPasswordPolicy(
        IReadOnlyList<PasswordPolicyDto> policies
    )
    {
        if (policies.Count == 1)
        {
            return policies[0];
        }

        var positiveExpiries = policies
            .Where(p => p.ExpiryDays.HasValue && p.ExpiryDays.Value > 0)
            .Select(p => p.ExpiryDays!.Value)
            .ToList();

        return new PasswordPolicyDto(
            MinLength: policies.Max(p => p.MinLength),
            MaxLength: policies.Min(p => p.MaxLength),
            RequireUppercase: policies.Any(p => p.RequireUppercase),
            RequireLowercase: policies.Any(p => p.RequireLowercase),
            RequireDigit: policies.Any(p => p.RequireDigit),
            RequireSpecial: policies.Any(p => p.RequireSpecial),
            ExpiryDays: positiveExpiries.Count > 0 ? positiveExpiries.Min() : null,
            HistoryCount: policies.Max(p => p.HistoryCount),
            CheckBreachedPasswords: policies.Any(p => p.CheckBreachedPasswords)
        );
    }
}
