using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Validates passwords against effective tenant security policies resolved by
/// <see cref="ISecurityPolicyService"/>, including complexity rules, 128-character ceiling,
/// embedded breached-password screening, personal/workspace identifier checks, and expiry evaluation.
/// </summary>
public class TenantPasswordValidator : ITenantPasswordValidator
{
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantPasswordValidator"/>.
    /// </summary>
    public TenantPasswordValidator(
        ISecurityPolicyService securityPolicyService,
        ILocalizer localizer
    )
    {
        _securityPolicyService = securityPolicyService;
        _l = localizer;
    }

    /// <inheritdoc />
    public Task<Result> ValidateAsync(
        string password,
        Guid? tenantId,
        CancellationToken ct = default
    ) => ValidateAsync(password, tenantId, null, ct);

    /// <inheritdoc />
    public async Task<Result> ValidateAsync(
        string password,
        Guid? tenantId,
        PasswordValidationContext? context,
        CancellationToken ct = default
    )
    {
        var effectiveTenantId = tenantId ?? context?.TenantId;
        var policy = await _securityPolicyService.GetPasswordPolicyAsync(effectiveTenantId, ct);

        var errors = new List<(string Code, string Message)>();
        var candidate = password ?? string.Empty;

        if (candidate.Length < policy.MinLength)
        {
            errors.Add(
                (
                    ErrorCodes.PasswordMinLength,
                    _l["password.minLength", new { min = policy.MinLength }]
                )
            );
        }

        if (candidate.Length > policy.MaxLength)
        {
            errors.Add(
                (
                    ErrorCodes.PasswordMaxLength,
                    _l["password.maxLength", new { max = policy.MaxLength }]
                )
            );
        }

        if (policy.RequireUppercase && !candidate.Any(char.IsUpper))
        {
            errors.Add((ErrorCodes.PasswordUppercase, _l["password.uppercase"]));
        }

        if (policy.RequireLowercase && !candidate.Any(char.IsLower))
        {
            errors.Add((ErrorCodes.PasswordLowercase, _l["password.lowercase"]));
        }

        if (policy.RequireDigit && !candidate.Any(char.IsDigit))
        {
            errors.Add((ErrorCodes.PasswordDigit, _l["password.digit"]));
        }

        if (policy.RequireSpecial && !candidate.Any(c => !char.IsLetterOrDigit(c)))
        {
            errors.Add((ErrorCodes.PasswordSpecial, _l["password.special"]));
        }

        if (policy.CheckBreachedPasswords && BreachedPasswordChecker.IsBreached(candidate))
        {
            errors.Add((ErrorCodes.PasswordBreached, _l["password.tooCommon"]));
        }

        if (
            policy.CheckBreachedPasswords
            && BreachedPasswordChecker.ContainsContextIdentifier(candidate, context)
        )
        {
            errors.Add(
                (ErrorCodes.PasswordContainsPersonalInfo, _l["password.containsPersonalInfo"])
            );
        }

        if (errors.Count > 0)
        {
            return Error.Validation(
                errors[0].Code,
                string.Join(". ", errors.Select(e => e.Message))
            );
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<TenantPasswordPolicyDto> GetPasswordPolicyAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var policy = await _securityPolicyService.GetPasswordPolicyAsync(tenantId, ct);
        return new TenantPasswordPolicyDto(
            MinLength: policy.MinLength,
            RequireUppercase: policy.RequireUppercase,
            RequireNumber: policy.RequireDigit,
            RequireSpecial: policy.RequireSpecial,
            RequireLowercase: policy.RequireLowercase,
            MaxLength: policy.MaxLength,
            HistoryCount: policy.HistoryCount,
            CheckBreachedPasswords: policy.CheckBreachedPasswords,
            ExpiryDays: policy.ExpiryDays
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
            return false;
        }

        var policy = await _securityPolicyService.GetPasswordPolicyAsync(tenantId, ct);
        if (!policy.ExpiryDays.HasValue || policy.ExpiryDays.Value <= 0)
        {
            return false;
        }

        var expiryDate = passwordLastChanged.Value.AddDays(policy.ExpiryDays.Value);
        return DateTime.UtcNow > expiryDate;
    }
}
