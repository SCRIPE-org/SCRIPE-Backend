using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Validates an operator onboarding setup token and returns safe onboarding metadata.
/// Blanks all PII on invalid, expired, locked, or already-activated tokens and encrypts <c>TenantId</c>.
/// </summary>
public sealed class ValidateSetupTokenQueryHandler
    : IRequestHandler<ValidateSetupTokenQuery, Result<SetupTokenInfo>>
{
    private readonly IUserRepository _userRepository;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="ValidateSetupTokenQueryHandler"/>.
    /// </summary>
    public ValidateSetupTokenQueryHandler(
        IUserRepository userRepository,
        ISecurityPolicyService securityPolicyService,
        IIdEncryptionService idEncryption,
        ITenantRepository? tenantRepository = null
    )
    {
        _userRepository = userRepository;
        _securityPolicyService = securityPolicyService;
        _idEncryption = idEncryption;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles <see cref="ValidateSetupTokenQuery"/> and returns setup token validity without leaking PII on failure.
    /// </summary>
    public async Task<Result<SetupTokenInfo>> Handle(
        ValidateSetupTokenQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return new SetupTokenInfo("", "", "", false, "Invalid token");
        }

        var tokenHash = HashToken(request.Token);
        var user = await _userRepository.GetBySetupTokenHashAsync(tokenHash, ct);

        if (
            user == null
            || user.IsDeleted
            || !user.IsActive
            || user.AccountSetupTokenFailedAttempts >= PasswordResetToken.MaxVerificationAttempts
            || await AccountSetupSecurityHelper.IsTenantUnavailableAsync(
                user,
                _tenantRepository,
                ct
            )
        )
        {
            return new SetupTokenInfo("", "", "", false, "Invalid or expired setup link");
        }

        if (user.IsAccountActivated)
        {
            return new SetupTokenInfo("", "", "", false, "Account already activated");
        }

        if (
            user.AccountSetupTokenExpiry.HasValue
            && user.AccountSetupTokenExpiry.Value < DateTime.UtcNow
        )
        {
            return new SetupTokenInfo(
                "",
                "",
                "",
                false,
                "Setup link has expired. Please request a new one."
            );
        }

        var policy = await _securityPolicyService.GetPasswordPolicyAsync(user.TenantId, ct);

        return new SetupTokenInfo(
            Username: user.Username,
            TenantName: user.Tenant?.Name ?? "",
            Email: user.Email,
            IsValid: true,
            PasswordMinLength: policy.MinLength,
            PasswordRequireUppercase: policy.RequireUppercase,
            PasswordRequireNumber: policy.RequireDigit,
            PasswordRequireSpecial: policy.RequireSpecial,
            UserId: _idEncryption.Encrypt(user.Id),
            FirstName: user.FirstName,
            LastName: user.LastName,
            PhoneNumber: user.PhoneNumber,
            ProfileImageUrl: user.ProfileImageUrl,
            TenantId: user.TenantId.HasValue ? _idEncryption.Encrypt(user.TenantId.Value) : null,
            PasswordPolicy: policy
        );
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
