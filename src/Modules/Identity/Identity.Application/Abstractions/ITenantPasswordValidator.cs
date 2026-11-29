using Core.Application.Common;

namespace Identity.Application.Abstractions;

/// <summary>
/// Validates passwords against tenant-specific settings.
/// Settings are inherited from parent tenant if not overridden.
/// </summary>
public interface ITenantPasswordValidator
{
    /// <summary>
    /// Validates a password against the tenant's security settings.
    /// Uses parent tenant settings if child tenant has no overrides.
    /// </summary>
    /// <param name="password">The password to validate</param>
    /// <param name="tenantId">The tenant ID (null for system-level)</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>Success if valid, Error with validation messages if invalid</returns>
    Task<Result> ValidateAsync(string password, Guid? tenantId, CancellationToken ct = default);

    /// <summary>
    /// Validates a password against the tenant's security settings and optional principal context
    /// (username, email, name, tenant code/name) to block personal-identifier passwords.
    /// </summary>
    Task<Result> ValidateAsync(
        string password,
        Guid? tenantId,
        PasswordValidationContext? context,
        CancellationToken ct = default
    );

    /// <summary>
    /// Checks if a user's password has expired based on tenant settings.
    /// </summary>
    /// <param name="passwordLastChanged">When the password was last changed</param>
    /// <param name="tenantId">The tenant ID</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>True if password has expired</returns>
    Task<bool> IsPasswordExpiredAsync(
        DateTime? passwordLastChanged,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets the effective password policy details for a tenant.
    /// </summary>
    Task<TenantPasswordPolicyDto> GetPasswordPolicyAsync(
        Guid? tenantId,
        CancellationToken ct = default
    );
}
