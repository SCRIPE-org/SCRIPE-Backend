using System.Security.Cryptography;
using System.Text;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Activates an admin account by consuming the setup token and setting the password.
/// Public endpoint — no auth required (token IS the authentication).
/// Single-use: token is cleared after successful activation.
/// </summary>
public sealed class ActivateAccountCommandHandler : IRequestHandler<ActivateAccountCommand, Result<ActivateAccountResult>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public ActivateAccountCommandHandler(
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        ITenantPasswordValidator passwordValidator,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _passwordValidator = passwordValidator;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ActivateAccountResult>> Handle(ActivateAccountCommand request, CancellationToken ct)
    {
        // === VALIDATION ===
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return new ActivateAccountResult(false, ErrorMessage: "Invalid setup link");
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            return new ActivateAccountResult(false, ErrorMessage: "Password is required");
        }

        if (request.Password != request.ConfirmPassword)
        {
            return new ActivateAccountResult(false, ErrorMessage: "Passwords do not match");
        }

        // === TOKEN LOOKUP ===
        var tokenHash = HashToken(request.Token);
        var admin = await _adminRepository.GetBySetupTokenHashAsync(tokenHash, ct);

        if (admin == null)
        {
            return new ActivateAccountResult(false, ErrorMessage: "Invalid or expired setup link");
        }

        if (admin.IsAccountActivated)
        {
            return new ActivateAccountResult(false, ErrorMessage: "Account already activated");
        }

        if (admin.AccountSetupTokenExpiry.HasValue && admin.AccountSetupTokenExpiry.Value < DateTime.UtcNow)
        {
            return new ActivateAccountResult(false, ErrorMessage: "Setup link has expired. Please contact your administrator to resend the invitation.");
        }

        // Validate password against tenant policy
        var passwordResult = await _passwordValidator.ValidateAsync(
            request.Password,
            admin.TenantId,
            ct
        );
        if (passwordResult.IsFailure)
        {
            return new ActivateAccountResult(false, ErrorMessage: passwordResult.Error.Message);
        }

        // === ACTIVATE ACCOUNT ===
        admin.PasswordHash = _passwordHasher.Hash(request.Password);
        admin.PasswordLastChanged = DateTime.UtcNow;
        admin.IsAccountActivated = true;
        admin.AccountSetupTokenHash = null;    // Clear token — single use
        admin.AccountSetupTokenExpiry = null;   // Clear expiry

        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        return new ActivateAccountResult(
            Success: true,
            AdminUsername: admin.Username,
            TenantName: admin.Tenant?.Name ?? ""
        );
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
