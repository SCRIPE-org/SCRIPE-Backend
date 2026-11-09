using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validates a setup token and returns basic info for the setup form.
/// Public endpoint — no auth required.
/// </summary>
public sealed class ValidateSetupTokenQueryHandler
    : IRequestHandler<ValidateSetupTokenQuery, Result<SetupTokenInfo>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly IIdEncryptionService _idEncryption;

    public ValidateSetupTokenQueryHandler(
        IAdminRepository adminRepository,
        ITenantPasswordValidator passwordValidator,
        IIdEncryptionService idEncryption
    )
    {
        _adminRepository = adminRepository;
        _passwordValidator = passwordValidator;
        _idEncryption = idEncryption;
    }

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
        var admin = await _adminRepository.GetBySetupTokenHashAsync(tokenHash, ct);

        if (admin == null)
        {
            // Don't reveal whether the token existed — just say invalid
            return new SetupTokenInfo("", "", "", false, "Invalid or expired setup link");
        }

        if (admin.IsAccountActivated)
        {
            return new SetupTokenInfo(
                admin.Username,
                admin.Tenant?.Name ?? "",
                admin.Email,
                false,
                "Account already activated"
            );
        }

        if (
            admin.AccountSetupTokenExpiry.HasValue
            && admin.AccountSetupTokenExpiry.Value < DateTime.UtcNow
        )
        {
            return new SetupTokenInfo(
                admin.Username,
                admin.Tenant?.Name ?? "",
                admin.Email,
                false,
                "Setup link has expired. Please request a new one."
            );
        }

        var policy = await _passwordValidator.GetPasswordPolicyAsync(admin.TenantId, ct);

        return new SetupTokenInfo(
            AdminUsername: admin.Username,
            TenantName: admin.Tenant?.Name ?? "",
            Email: admin.Email,
            IsValid: true,
            PasswordMinLength: policy.MinLength,
            PasswordRequireUppercase: policy.RequireUppercase,
            PasswordRequireNumber: policy.RequireNumber,
            PasswordRequireSpecial: policy.RequireSpecial,
            AdminId: _idEncryption.Encrypt(admin.Id),
            FirstName: admin.FirstName,
            LastName: admin.LastName,
            PhoneNumber: admin.PhoneNumber,
            ProfileImageUrl: admin.ProfileImageUrl,
            TenantId: admin.TenantId
        );
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
