using System.Security.Cryptography;
using System.Text;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validates a setup token and returns basic info for the setup form.
/// Public endpoint — no auth required.
/// </summary>
public sealed class ValidateSetupTokenQueryHandler : IQueryHandler<ValidateSetupTokenQuery, SetupTokenInfo>
{
    private readonly IAdminRepository _adminRepository;

    public ValidateSetupTokenQueryHandler(IAdminRepository adminRepository)
    {
        _adminRepository = adminRepository;
    }

    public async Task<Result<SetupTokenInfo>> Handle(ValidateSetupTokenQuery request, CancellationToken ct)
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
            return new SetupTokenInfo(admin.Username, admin.Tenant?.Name ?? "", admin.Email, false, "Account already activated");
        }

        if (admin.AccountSetupTokenExpiry.HasValue && admin.AccountSetupTokenExpiry.Value < DateTime.UtcNow)
        {
            return new SetupTokenInfo(admin.Username, admin.Tenant?.Name ?? "", admin.Email, false, "Setup link has expired. Please request a new one.");
        }

        return new SetupTokenInfo(
            AdminUsername: admin.Username,
            TenantName: admin.Tenant?.Name ?? "",
            Email: admin.Email,
            IsValid: true
        );
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
